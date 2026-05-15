using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UNDI.Api.Ocr;
using UNDI.Api.Persistence;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;
using UNDI.Api.Processing;

namespace UNDI.Api.Tests.Jobs;

/// <summary>
/// Integration tests for ballot processing pipeline (Cycle 3.9).
/// Tests the interaction between:
///   - IBallotProcessingService.ProcessAsync(BallotJob, CancellationToken)
///   - IOcrClient.PostAsync(OcrRequest, CancellationToken)
///   - Matcher.Match() for fuzzy lookup
///   - EF Core persistence of BallotCells
///
/// Fixture: PostgreSQL + Testcontainers (postgres:16-alpine).
/// Seed: 1 org, 1 template, 3 categories, 3 candidates, 1 ballot (Status=Queued).
///
/// Architect verdict (Cycle 3.9): locked per plan-001 lines 769–791
///   - IOcrClient registered as typed HttpClient with Polly retry (3× on 502)
///   - OcrRequest contracts: ImageUrl, ElectionId, Categories[], BallotValues[]
///   - OcrResponse: Cells (CellResult[])
///   - OcrException hierarchy: abstract base + sealed OcrQuotaException, OcrNetworkException, OcrParseException
///   - BallotJob: internal sealed record in UNDI.Api.Processing
///   - BallotProcessor: BackgroundService, extracts ProcessAsync to IBallotProcessingService
///   - Polly v10 + Microsoft.Extensions.Http.Resilience; NO retry on 503 quota
///   - BallotProcessingMetrics: Meter, Counter (undi_ballot_jobs_total), Histogram (undi_ballot_processing_duration_seconds)
///   - RosterIndex precompute: IndexedCandidate with NormalizedFullName, NormalizedAliases, phonetic primaries
/// </summary>
[Collection(nameof(PostgresCollection))]
public sealed class BallotProcessorTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture;

    // Seeded IDs, populated in InitializeAsync
    private Guid _electionId;
    private Guid _category1Id;
    private Guid _category2Id;
    private Guid _category3Id;
    private Guid _candidate1Id;
    private Guid _candidate2Id;
    private Guid _candidate3Id;
    private Guid _ballotId;

    public BallotProcessorTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await _fixture.ResetAsync();

        await using var ctx = _fixture.CreateDbContext();

        // Seed: 1 org, 1 template
        var org = new Organisation { Name = "BallotProcessor Test Org" };
        ctx.Organisations.Add(org);

        var template = new BallotTemplate
        {
            Organisation = org,
            Name = "Test Template",
        };
        ctx.BallotTemplates.Add(template);

        // Seed: 1 election, permissive group policy (all candidates sent to OCR)
        var election = new Election
        {
            Organisation = org,
            Template = template,
            Name = "Test Election",
            Status = ElectionStatus.Draft,
            GroupPolicy = GroupPolicy.Permissive,
        };
        ctx.Elections.Add(election);
        await ctx.SaveChangesAsync();
        _electionId = election.Id;

        // Seed: 3 categories (no required_group → all candidates eligible)
        var cat1 = new Category
        {
            Template = template,
            Title = "President",
            RequiredGroup = null,
            DisplayOrder = 1,
            Required = true,
        };
        var cat2 = new Category
        {
            Template = template,
            Title = "Vice President",
            RequiredGroup = null,
            DisplayOrder = 2,
            Required = true,
        };
        var cat3 = new Category
        {
            Template = template,
            Title = "Treasurer",
            RequiredGroup = null,
            DisplayOrder = 3,
            Required = true,
        };
        ctx.Categories.AddRange(cat1, cat2, cat3);
        await ctx.SaveChangesAsync();
        _category1Id = cat1.Id;
        _category2Id = cat2.Id;
        _category3Id = cat3.Id;

        // Seed: 3 candidates (no groups, eligible for all categories)
        var cand1 = new Candidate
        {
            ElectionId = _electionId,
            FullName = "Alice Smith",
            Aliases = ["alice"],
            Groups = [],
        };
        var cand2 = new Candidate
        {
            ElectionId = _electionId,
            FullName = "Bob Johnson",
            Aliases = ["bob"],
            Groups = [],
        };
        var cand3 = new Candidate
        {
            ElectionId = _electionId,
            FullName = "Charlie Brown",
            Aliases = ["charlie"],
            Groups = [],
        };
        ctx.Candidates.AddRange(cand1, cand2, cand3);
        await ctx.SaveChangesAsync();
        _candidate1Id = cand1.Id;
        _candidate2Id = cand2.Id;
        _candidate3Id = cand3.Id;

        // Seed: 1 ballot in Queued status
        var ballot = new Ballot
        {
            ElectionId = _electionId,
            ImageUrl = "https://example.com/ballot.jpg",
            Status = BallotStatus.Queued,
        };
        ctx.Ballots.Add(ballot);
        await ctx.SaveChangesAsync();
        _ballotId = ballot.Id;
    }

    public async Task DisposeAsync()
    {
        // Fixture cleanup handled by xUnit collection fixture
        await Task.CompletedTask;
    }

    /// <summary>
    /// Process_WritesExpectedCells: Mock IOcrClient.PostAsync to return 3 CellResults
    /// (one per category). After ProcessAsync completes, verify:
    ///   - 3 BallotCells exist in the database
    ///   - ballot.Status == Done
    /// </summary>
    [Fact]
    public async Task Process_WritesExpectedCells()
    {
        // Arrange
        var ballotJob = new BallotJob(_ballotId);
        var fakeOcrClient = new FakeOcrClient();

        // Mock response: 3 cells, one per category, each matching a candidate exactly.
        fakeOcrClient.SetResponse(new OcrResponse
        {
            Cells = new[]
            {
                new CellResult(
                    CategoryId: _category1Id,
                    RawText: "Alice Smith",
                    MatchedValueId: _candidate1Id.ToString(),
                    MatchedValueName: "Alice Smith",
                    Confidence: 1.0m,
                    Rosak: false,
                    MultiName: false),
                new CellResult(
                    CategoryId: _category2Id,
                    RawText: "Bob Johnson",
                    MatchedValueId: _candidate2Id.ToString(),
                    MatchedValueName: "Bob Johnson",
                    Confidence: 1.0m,
                    Rosak: false,
                    MultiName: false),
                new CellResult(
                    CategoryId: _category3Id,
                    RawText: "Charlie Brown",
                    MatchedValueId: _candidate3Id.ToString(),
                    MatchedValueName: "Charlie Brown",
                    Confidence: 1.0m,
                    Rosak: false,
                    MultiName: false),
            },
        });

        var processingService = new BallotProcessingService(
            _fixture.CreateDbContext(),
            fakeOcrClient);

        // Act
        await processingService.ProcessAsync(ballotJob, CancellationToken.None);

        // Assert
        await using var ctx = _fixture.CreateDbContext();
        var ballotCells = ctx.BallotCells.Where(bc => bc.BallotId == _ballotId).ToList();
        ballotCells.Should().HaveCount(3);

        var ballot = ctx.Ballots.First(b => b.Id == _ballotId);
        ballot.Status.Should().Be(BallotStatus.Done);
    }

    /// <summary>
    /// Process_OcrQuotaError_SetsBallotError: Mock IOcrClient.PostAsync to throw
    /// OcrQuotaException. After ProcessAsync completes, verify:
    ///   - ballot.Status == Error
    ///   - ballot.ErrorMessage contains "quota"
    /// </summary>
    [Fact]
    public async Task Process_OcrQuotaError_SetsBallotError()
    {
        // Arrange
        var ballotJob = new BallotJob(_ballotId);
        var fakeOcrClient = new FakeOcrClient();

        // Mock response: throw OcrQuotaException
        fakeOcrClient.SetException(
            new OcrQuotaException("rate limit exceeded", retryAfter: TimeSpan.FromSeconds(60)));

        var processingService = new BallotProcessingService(
            _fixture.CreateDbContext(),
            fakeOcrClient);

        // Act
        await processingService.ProcessAsync(ballotJob, CancellationToken.None);

        // Assert
        await using var ctx = _fixture.CreateDbContext();
        var ballot = ctx.Ballots.First(b => b.Id == _ballotId);
        ballot.Status.Should().Be(BallotStatus.Error);
        ballot.ErrorMessage!.ToLowerInvariant().Should().Contain("quota");
    }

    /// <summary>
    /// Process_OcrNetworkError_RetriesAndSucceeds: Wire a real HttpClient with a fake
    /// HttpMessageHandler that returns 502 twice, then 200 with valid OCR response on
    /// third attempt. Polly resilience policy should retry exactly 3 times.
    /// After ProcessAsync completes successfully, verify:
    ///   - ballot.Status == Done
    ///   - handler was called exactly 3 times
    /// </summary>
    [Fact]
    public async Task Process_OcrNetworkError_RetriesAndSucceeds()
    {
        // Arrange
        var ballotJob = new BallotJob(_ballotId);
        var callCount = 0;

        var fakeHandler = new FakeHttpMessageHandler((request) =>
        {
            callCount++;
            if (callCount < 3)
            {
                // Return 502 Bad Gateway on first two calls
                return new HttpResponseMessage(System.Net.HttpStatusCode.BadGateway);
            }
            // Return 200 OK with valid JSON on third call
            var responseContent = new
            {
                cells = new[]
                {
                    new
                    {
                        category_id = _category1Id.ToString(),
                        raw_text = "Alice Smith",
                        matched_value_id = _candidate1Id.ToString(),
                        matched_value_name = "Alice Smith",
                        confidence = 1.0,
                        rosak = false,
                        multi_name = false,
                    },
                },
            };
            var json = System.Text.Json.JsonSerializer.Serialize(responseContent);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
            };
        });

        // Wire real DI with Polly resilience handler (production parity)
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(
            new OcrOptions { BaseUrl = "http://localhost:8000" }));
        services.AddHttpClient<IOcrClient, OcrClient>((sp, c) =>
            c.BaseAddress = new Uri(sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<OcrOptions>>().Value.BaseUrl))
            .ConfigurePrimaryHttpMessageHandler(() => fakeHandler)
            .AddOcrResilienceHandler();   // TODO GREEN: AddOcrResilienceHandler must exist in UNDI.Api.Ocr

        var sp = services.BuildServiceProvider();
        var ocrClient = sp.GetRequiredService<IOcrClient>();

        var processingService = new BallotProcessingService(
            _fixture.CreateDbContext(),
            ocrClient);

        // Act
        await processingService.ProcessAsync(ballotJob, CancellationToken.None);

        // Assert
        await using var ctx = _fixture.CreateDbContext();
        var ballot = ctx.Ballots.First(b => b.Id == _ballotId);
        ballot.Status.Should().Be(BallotStatus.Done);
        callCount.Should().Be(3);
    }
}

/// <summary>
/// Fake IOcrClient for unit testing — returns preset responses or exceptions.
/// </summary>
internal sealed class FakeOcrClient : IOcrClient
{
    private OcrResponse? _response;
    private Exception? _exception;

    public void SetResponse(OcrResponse response) => _response = response;
    public void SetException(Exception exception) => _exception = exception;

    public async Task<OcrResponse> PostAsync(OcrRequest request, CancellationToken cancellationToken)
    {
        await Task.Yield();

        if (_exception != null)
        {
            throw _exception;
        }

        if (_response == null)
        {
            throw new InvalidOperationException("FakeOcrClient: no response or exception configured");
        }

        return _response;
    }
}

/// <summary>
/// Fake HttpMessageHandler for testing retry logic with real HTTP semantics.
/// </summary>
internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

    public FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        _handler = handler;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var response = _handler(request);
        return Task.FromResult(response);
    }
}
