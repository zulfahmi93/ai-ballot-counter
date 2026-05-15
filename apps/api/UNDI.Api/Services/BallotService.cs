using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using UNDI.Api.Endpoints.Dtos;
using UNDI.Api.Persistence;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;
using UNDI.Api.Processing;

namespace UNDI.Api.Services;

/// <inheritdoc />
public sealed class BallotService : IBallotService
{
    private readonly ApplicationDbContext _db;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;
    private readonly ChannelWriter<BallotJob> _queue;
    private readonly ILogger<BallotService> _logger;

    public BallotService(
        ApplicationDbContext db,
        IHttpClientFactory httpClientFactory,
        IConfiguration config,
        ChannelWriter<BallotJob> queue,
        ILogger<BallotService> logger)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
        _config = config;
        _queue = queue;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<Guid> UploadAndEnqueueAsync(
        Guid electionId,
        Stream image,
        long imageLength,
        string contentType,
        string userJwt,
        CancellationToken ct)
    {
        var ballotId = Guid.NewGuid();
        var supabaseUrl = _config["SUPABASE_URL"] ?? _config["Supabase:Url"] ?? string.Empty;
        var supabaseKey = _config["SUPABASE_PUBLISHABLE_KEY"] ?? _config["Supabase:AnonKey"] ?? string.Empty;

        var storagePath = $"ballots/{electionId}/{ballotId}.jpg";
        var publicUrl = $"{supabaseUrl}/storage/v1/object/public/{storagePath}";

        if (!string.IsNullOrEmpty(supabaseUrl))
        {
            var storageUploadUrl = $"{supabaseUrl}/storage/v1/object/{storagePath}";
            var imageBytes = new byte[imageLength];
            await image.ReadExactlyAsync(imageBytes.AsMemory(0, imageBytes.Length), ct);

            var storageClient = _httpClientFactory.CreateClient("SupabaseStorage");
            using var uploadContent = new ByteArrayContent(imageBytes);
            uploadContent.Headers.ContentType = new(contentType);

            using var uploadRequest = new HttpRequestMessage(HttpMethod.Put, storageUploadUrl)
            {
                Content = uploadContent,
            };

            if (!string.IsNullOrEmpty(userJwt))
            {
                uploadRequest.Headers.TryAddWithoutValidation("Authorization", userJwt);
            }

            if (!string.IsNullOrEmpty(supabaseKey))
            {
                uploadRequest.Headers.TryAddWithoutValidation("apikey", supabaseKey);
            }

            uploadRequest.Headers.TryAddWithoutValidation("x-upsert", "false");

            var uploadResponse = await storageClient.SendAsync(uploadRequest, ct);
            if (!uploadResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Supabase Storage upload failed for ballot {BallotId}: HTTP {StatusCode}",
                    ballotId, (int)uploadResponse.StatusCode);

                throw new BallotStorageException(
                    $"Storage upload failed: {uploadResponse.StatusCode}", ballotId);
            }
        }
        else
        {
            // No Supabase URL configured — test or local-dev environment.
            publicUrl = $"https://example.com/storage/ballots/{electionId}/{ballotId}.jpg";
            _logger.LogDebug(
                "SUPABASE_URL not configured; skipping storage upload for ballot {BallotId}.",
                ballotId);
        }

        var ballot = new Ballot
        {
            Id = ballotId,
            ElectionId = electionId,
            ImageUrl = publicUrl,
            Status = BallotStatus.Queued,
        };

        _db.Ballots.Add(ballot);
        await _db.SaveChangesAsync(ct);

        await _queue.WriteAsync(new BallotJob(ballotId), ct);

        _logger.LogInformation(
            "Ballot {BallotId} created and enqueued for election {ElectionId}.",
            ballotId, electionId);

        return ballotId;
    }

    /// <inheritdoc />
    public async Task<BallotResponse?> GetByIdAsync(Guid ballotId, CancellationToken ct)
    {
        var ballot = await _db.Ballots.FindAsync([ballotId], ct);
        if (ballot is null) return null;

        var cells = await _db.BallotCells
            .Where(bc => bc.BallotId == ballotId)
            .ToListAsync(ct);

        var cellResponses = cells.Select(c => new BallotCellResponse(
            c.Id,
            c.BallotId,
            c.CategoryId,
            c.RawOcrText,
            c.SuggestedCandidateId,
            c.Confidence,
            c.Status.ToString(),
            c.RosakReason?.ToString(),
            c.OverrideCandidateId)).ToList();

        return new BallotResponse(
            ballot.Id,
            ballot.ElectionId,
            ballot.Status.ToString(),
            ballot.ImageUrl,
            ballot.CreatedAt,
            ballot.UpdatedAt,
            cellResponses);
    }
}

/// <summary>Thrown when Supabase Storage rejects an upload.</summary>
public sealed class BallotStorageException(string message, Guid ballotId)
    : Exception(message)
{
    public Guid BallotId { get; } = ballotId;
}
