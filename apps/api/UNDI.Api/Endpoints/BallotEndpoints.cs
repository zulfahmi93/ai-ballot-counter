using UNDI.Api.Endpoints.Dtos;
using UNDI.Api.Persistence;
using UNDI.Api.Services;

namespace UNDI.Api.Endpoints;

/// <summary>
/// Registers ballot-related Minimal API endpoints.
/// POST /api/elections/{id}/ballots
/// GET  /api/ballots/{id}
/// HTTP concerns (multipart parsing, magic-bytes validation, Content-Type check) live here.
/// Business logic (storage upload, DB insert, queue) is delegated to IBallotService.
/// </summary>
public static class BallotEndpoints
{
    public static IEndpointRouteBuilder MapBallotEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").RequireAuthorization();

        // POST /api/elections/{id}/ballots — multipart upload
        group.MapPost("/elections/{id:guid}/ballots", UploadBallot)
            .WithName("UploadBallot")
            .WithSummary("Upload a ballot image and enqueue it for OCR processing")
            .Produces<UploadBallotResponse>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .DisableAntiforgery();

        // GET /api/ballots/{id} — returns BallotResponse with embedded cells
        group.MapGet("/ballots/{id:guid}", GetBallot)
            .WithName("GetBallot")
            .WithSummary("Get ballot status and embedded cell results")
            .Produces<BallotResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> UploadBallot(
        Guid id,
        IFormFile? image,
        ApplicationDbContext db,
        IBallotService ballotService,
        HttpContext httpContext,
        CancellationToken ct)
    {
        // Check election exists (HTTP concern: 404 before reading the body further)
        var election = await db.Elections.FindAsync([id], ct);
        if (election is null)
        {
            return Results.Problem(
                detail: $"Election {id} not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        // Validate image field present
        if (image is null)
        {
            return Results.Problem(
                title: "Validation Error",
                detail: "image field is required.",
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        // Validate JPEG magic bytes (FF D8 FF) — primary check.
        using var stream = image.OpenReadStream();
        var header = new byte[3];
        var totalRead = 0;
        while (totalRead < 3)
        {
            var n = await stream.ReadAsync(header.AsMemory(totalRead, 3 - totalRead), ct);
            if (n == 0) break;
            totalRead += n;
        }
        if (totalRead < 3 || header[0] != 0xFF || header[1] != 0xD8 || header[2] != 0xFF)
        {
            return Results.Problem(
                title: "Validation Error",
                detail: "image must be a valid JPEG (magic bytes 0xFF 0xD8 0xFF).",
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        // Require Content-Type to start with "image/jpeg" when it is set.
        // Magic-bytes gate above is the primary guard; this closes the gap for clients
        // that send an explicit non-JPEG MIME type.
        var contentType = image.ContentType ?? string.Empty;
        if (!string.IsNullOrEmpty(contentType)
            && !contentType.StartsWith("image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Problem(
                title: "Validation Error",
                detail: "image must be a JPEG file (Content-Type must start with image/jpeg).",
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        // Reset stream to beginning so BallotService reads the full image.
        stream.Seek(0, SeekOrigin.Begin);
        var userJwt = httpContext.Request.Headers.Authorization.FirstOrDefault() ?? string.Empty;
        var resolvedContentType = string.IsNullOrEmpty(contentType) ? "image/jpeg" : contentType;

        try
        {
            var ballotId = await ballotService.UploadAndEnqueueAsync(
                id, stream, image.Length, resolvedContentType, userJwt, ct);

            return Results.Accepted($"/api/ballots/{ballotId}", new UploadBallotResponse(ballotId));
        }
        catch (BallotStorageException ex)
        {
            return Results.Problem(
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static async Task<IResult> GetBallot(
        Guid id,
        IBallotService ballotService,
        CancellationToken ct)
    {
        var result = await ballotService.GetByIdAsync(id, ct);
        if (result is null)
        {
            return Results.Problem(
                detail: $"Ballot {id} not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return Results.Ok(result);
    }
}
