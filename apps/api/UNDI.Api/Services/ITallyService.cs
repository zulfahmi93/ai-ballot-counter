using UNDI.Api.Endpoints.Dtos;

namespace UNDI.Api.Services;

/// <summary>
/// Provides tally data for an election.
/// The tally aggregates only <c>Accepted</c> ballot cells and resolves
/// <c>override_candidate_id</c> over <c>suggested_candidate_id</c> per the
/// architect-locked SQL (plan-001 §7).
/// </summary>
public interface ITallyService
{
    /// <summary>
    /// Returns the full vote tally for an election, grouped by category.
    /// </summary>
    /// <param name="electionId">Election to tally.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Ordered list of category groups, each containing candidates with their vote counts.
    /// Returns an empty list (not null) when the election has no accepted cells.
    /// </returns>
    Task<IReadOnlyList<TallyResponseItem>> GetTallyAsync(Guid electionId, CancellationToken ct);

    /// <summary>
    /// Streams raw tally rows for an election; used by the CSV export endpoint.
    /// Rows are ordered by <c>display_order ASC, votes DESC, full_name ASC</c>.
    /// </summary>
    IAsyncEnumerable<TallyRow> StreamRowsAsync(Guid electionId, CancellationToken ct);
}
