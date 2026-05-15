using UNDI.Api.Endpoints.Dtos;

namespace UNDI.Api.Services;

/// <summary>
/// Orchestrates ballot upload, storage, and OCR-queue enqueueing.
/// HTTP-layer concerns (multipart parsing, magic-bytes validation, Content-Type check)
/// remain in <c>BallotEndpoints</c> and are not delegated here; the service receives
/// an already-validated stream and content-type string.
/// </summary>
public interface IBallotService
{
    /// <summary>
    /// Uploads the ballot image to Supabase Storage, inserts a <c>Ballot</c> row,
    /// and enqueues it for OCR processing.
    /// </summary>
    /// <param name="electionId">Parent election ID.</param>
    /// <param name="image">Validated JPEG stream (caller must keep open until method returns).</param>
    /// <param name="imageLength">Length of the image in bytes.</param>
    /// <param name="contentType">MIME type of the image (e.g. "image/jpeg").</param>
    /// <param name="userJwt">Bearer token forwarded to Supabase Storage for RLS.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The newly created ballot ID.</returns>
    Task<Guid> UploadAndEnqueueAsync(
        Guid electionId,
        Stream image,
        long imageLength,
        string contentType,
        string userJwt,
        CancellationToken ct);

    /// <summary>
    /// Returns ballot details with embedded cells, or <c>null</c> if not found.
    /// </summary>
    Task<BallotResponse?> GetByIdAsync(Guid ballotId, CancellationToken ct);
}
