using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UNDI.Api.Matching;
using UNDI.Api.Ocr;
using UNDI.Api.Persistence;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;
using UNDI.Api.Processing.Telemetry;

namespace UNDI.Api.Processing;

/// <summary>
/// Scoped implementation of <see cref="IBallotProcessingService"/>.
/// Orchestrates the full ballot pipeline:
/// DB load → OCR request → match/route → cell insert → status update.
/// Architect §6 — Cycle 3.9 (locked).
/// </summary>
public sealed class BallotProcessingService : IBallotProcessingService
{
    private readonly ApplicationDbContext _db;
    private readonly IOcrClient _ocrClient;
    private readonly IMatcher _matcher;
    private readonly MatchingOptions _matchingOptions;
    private readonly BallotProcessingMetrics _metrics;
    private readonly ILogger<BallotProcessingService> _logger;

    /// <summary>
    /// Test-only 2-arg constructor. Constructs internal defaults:
    /// a default-options <see cref="Matcher"/>, default <see cref="MatchingOptions"/>,
    /// and a no-op <see cref="BallotProcessingMetrics"/>. Architect §6 pick-A — Cycle 3.9.
    /// </summary>
    internal BallotProcessingService(ApplicationDbContext db, IOcrClient ocrClient)
        : this(
            db,
            ocrClient,
            new Matcher(),
            new MatchingOptions(),
            new BallotProcessingMetrics(),
            NullLogger<BallotProcessingService>.Instance)
    {
    }

    /// <summary>
    /// Production constructor — all dependencies resolved via DI.
    /// </summary>
    public BallotProcessingService(
        ApplicationDbContext db,
        IOcrClient ocrClient,
        IMatcher matcher,
        IOptions<MatchingOptions> matchingOptions,
        BallotProcessingMetrics metrics,
        ILogger<BallotProcessingService> logger)
        : this(db, ocrClient, matcher, matchingOptions.Value, metrics, logger)
    {
    }

    private BallotProcessingService(
        ApplicationDbContext db,
        IOcrClient ocrClient,
        IMatcher matcher,
        MatchingOptions matchingOptions,
        BallotProcessingMetrics metrics,
        ILogger<BallotProcessingService> logger)
    {
        _db = db;
        _ocrClient = ocrClient;
        _matcher = matcher;
        _matchingOptions = matchingOptions;
        _metrics = metrics;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task ProcessAsync(BallotJob job, CancellationToken cancellationToken)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        Guid electionId = default;
        BallotProcessingOutcome outcome = BallotProcessingOutcome.Unexpected;

        // Step 1: Load ballot and mark as Processing.
        var ballot = await _db.Ballots
            .FirstOrDefaultAsync(b => b.Id == job.BallotId, cancellationToken);

        if (ballot is null)
        {
            _logger.LogError("Ballot {BallotId} not found", job.BallotId);
            return;
        }

        ballot.Status = BallotStatus.Processing;
        await _db.SaveChangesAsync(cancellationToken);

        electionId = ballot.ElectionId;

        try
        {
            // Step 2: Load election, categories and candidates.
            var election = await _db.Elections
                .FirstAsync(e => e.Id == ballot.ElectionId, cancellationToken);

            var categories = await _db.Categories
                .Where(c => c.TemplateId == election.TemplateId)
                .ToListAsync(cancellationToken);

            var allCandidates = await _db.Candidates
                .Where(c => c.ElectionId == election.Id)
                .ToListAsync(cancellationToken);

            var policy = election.GroupPolicy;

            // Step 3: Build OcrRequest.
            var ocrCategories = categories
                .Select(c => new OcrCategory(c.Id.ToString(), c.Title, c.RequiredGroup))
                .ToList();

            // ballot_values = global filtered union, deduped by Id.
            // Strict: union over GroupFilterService.GetEligibleCandidates per category.
            // Permissive: all candidates verbatim.
            IReadOnlyList<OcrBallotValue> ballotValues;
            if (policy == GroupPolicy.Strict)
            {
                var seen = new HashSet<Guid>();
                var union = new List<Candidate>();
                foreach (var cat in categories)
                {
                    var eligible = GroupFilterService.GetEligibleCandidates(cat, allCandidates, GroupPolicy.Strict);
                    foreach (var cand in eligible)
                    {
                        if (seen.Add(cand.Id))
                        {
                            union.Add(cand);
                        }
                    }
                }

                ballotValues = union
                    .Select(c => new OcrBallotValue(c.Id.ToString(), c.FullName, c.Aliases))
                    .ToList();
            }
            else
            {
                ballotValues = allCandidates
                    .Select(c => new OcrBallotValue(c.Id.ToString(), c.FullName, c.Aliases))
                    .ToList();
            }

            var ocrRequest = new OcrRequest(
                ballot.ImageUrl,
                election.Id.ToString(),
                ocrCategories,
                ballotValues);

            // Step 4: Call OCR service (Polly retries are baked into the HttpClient pipeline).
            var ocrResponse = await _ocrClient.PostAsync(ocrRequest, cancellationToken);

            // Step 5: For each cell, match + route + build BallotCell entity.
            var categoryMap = categories.ToDictionary(c => c.Id);

            foreach (var cell in ocrResponse.Cells)
            {
                if (!categoryMap.TryGetValue(cell.CategoryId, out var category))
                {
                    _logger.LogWarning(
                        "OCR returned unknown CategoryId {CategoryId} for ballot {BallotId}",
                        cell.CategoryId, job.BallotId);
                    continue;
                }

                // Per-category eligible candidates for matching.
                var eligibleForCategory = GroupFilterService.GetEligibleCandidates(
                    category, allCandidates, policy);

                var index = RosterIndex.Build(eligibleForCategory);
                var matchResult = _matcher.Match(cell.RawText, index);

                // Build GroupCheck: check if matched candidate's groups satisfy category.
                GroupCheck groupCheck;
                if (matchResult.CandidateId is { } matchedId)
                {
                    var matchedCandidate = allCandidates.FirstOrDefault(c => c.Id == matchedId);
                    if (matchedCandidate is not null && category.RequiredGroup is not null)
                    {
                        var satisfies = (matchedCandidate.Groups?.Length ?? 0) == 0
                            || matchedCandidate.Groups!.Contains(category.RequiredGroup);
                        groupCheck = satisfies
                            ? GroupCheck.Ok()
                            : GroupCheck.Violation(category.RequiredGroup, matchedCandidate.Groups ?? []);
                    }
                    else
                    {
                        groupCheck = GroupCheck.Ok();
                    }
                }
                else
                {
                    groupCheck = GroupCheck.Ok();
                }

                var (status, rosakReason) = RoutingService.Route(
                    matchResult,
                    groupCheck,
                    policy,
                    rosak: cell.Rosak,
                    multiName: cell.MultiName,
                    options: _matchingOptions);

                var ballotCell = new BallotCell
                {
                    BallotId = job.BallotId,
                    CategoryId = cell.CategoryId,
                    RawOcrText = cell.RawText,
                    SuggestedCandidateId = matchResult.CandidateId,
                    // Confidence is null when match is NoMatch (confidence == 0m).
                    Confidence = matchResult.Confidence > 0m ? matchResult.Confidence : null,
                    Status = status,
                    RosakReason = rosakReason,
                };

                _db.BallotCells.Add(ballotCell);
            }

            // Step 6: Mark ballot done and flush all cell inserts in one round-trip.
            ballot.Status = BallotStatus.Done;
            await _db.SaveChangesAsync(cancellationToken);
            outcome = BallotProcessingOutcome.Success;
        }
        catch (OcrQuotaException ex)
        {
            _logger.LogWarning(ex, "OCR quota exceeded for ballot {BallotId}", job.BallotId);
            ballot.Status = BallotStatus.Error;
            ballot.ErrorMessage = $"quota: {ex.Message}";
            outcome = BallotProcessingOutcome.QuotaExceeded;
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (OcrNetworkException ex)
        {
            _logger.LogWarning(ex, "OCR network error for ballot {BallotId}", job.BallotId);
            ballot.Status = BallotStatus.Error;
            ballot.ErrorMessage = $"network: {ex.Message}";
            outcome = BallotProcessingOutcome.NetworkError;
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (OcrParseException ex)
        {
            _logger.LogWarning(ex, "OCR parse error for ballot {BallotId}", job.BallotId);
            ballot.Status = BallotStatus.Error;
            ballot.ErrorMessage = $"parse: {ex.Message}";
            outcome = BallotProcessingOutcome.ParseError;
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error processing ballot {BallotId}", job.BallotId);
            ballot.Status = BallotStatus.Error;
            ballot.ErrorMessage = $"unexpected: {ex.GetType().Name}";
            outcome = BallotProcessingOutcome.Unexpected;
            await _db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(started);
            _metrics.RecordJobCompleted(electionId, outcome, elapsed);
        }
    }
}

/// <summary>
/// Minimal no-op ILogger implementation for the 2-arg test constructor path.
/// Avoids a dependency on Microsoft.Extensions.Logging.Abstractions NullLogger
/// which needs the package import.
/// </summary>
file sealed class NullLogger<T> : ILogger<T>
{
    public static readonly NullLogger<T> Instance = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => false;
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    { }
}
