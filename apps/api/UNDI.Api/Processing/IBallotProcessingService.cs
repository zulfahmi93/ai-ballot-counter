namespace UNDI.Api.Processing;

/// <summary>
/// Scoped service that executes the full ballot processing pipeline for a
/// single <see cref="BallotJob"/>: OCR → matching → routing → EF Core persistence.
/// Architect §6 — Cycle 3.9 (locked).
/// </summary>
public interface IBallotProcessingService
{
    /// <summary>
    /// Processes the ballot identified by <paramref name="job"/>.
    /// On completion the ballot's <c>Status</c> is updated to either
    /// <c>Done</c> (success) or <c>Error</c> (any OCR or unexpected failure).
    /// </summary>
    Task ProcessAsync(BallotJob job, CancellationToken cancellationToken);
}
