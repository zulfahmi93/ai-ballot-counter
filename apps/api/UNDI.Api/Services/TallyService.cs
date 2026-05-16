using Microsoft.EntityFrameworkCore;
using Npgsql;
using UNDI.Api.Endpoints.Dtos;
using UNDI.Api.Persistence;

namespace UNDI.Api.Services;

/// <inheritdoc />
public sealed class TallyService : ITallyService
{
    // Architect §7 tally SQL — extended in Cycle 3.10 amendment to surface required_group.
    private const string TallySql = @"
SELECT c.id AS category_id, c.title AS category_title, c.required_group,
       COALESCE(bc.override_candidate_id, bc.suggested_candidate_id) AS candidate_id,
       cand.full_name, COUNT(*)::int AS votes
FROM ballot_cells bc
JOIN ballots b ON b.id = bc.ballot_id
JOIN categories c ON c.id = bc.category_id
JOIN candidates cand ON cand.id = COALESCE(bc.override_candidate_id, bc.suggested_candidate_id)
WHERE b.election_id = @electionId
  AND bc.status = 'accepted'
  AND COALESCE(bc.override_candidate_id, bc.suggested_candidate_id) IS NOT NULL
GROUP BY c.id, c.title, c.required_group, c.display_order, candidate_id, cand.full_name
ORDER BY c.display_order ASC, votes DESC, cand.full_name ASC;";

    private readonly ApplicationDbContext _db;

    public TallyService(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TallyResponseItem>> GetTallyAsync(
        Guid electionId, CancellationToken ct)
    {
        var rows = await ExecuteQueryAsync(electionId, ct);
        return AggregateRows(rows);
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<TallyRow> StreamRowsAsync(
        Guid electionId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var rows = await ExecuteQueryAsync(electionId, ct);
        foreach (var row in rows)
        {
            ct.ThrowIfCancellationRequested();
            yield return row;
        }
    }

    private async Task<List<TallyRow>> ExecuteQueryAsync(Guid electionId, CancellationToken ct)
    {
        var param = new NpgsqlParameter("electionId", electionId);
        return await _db.Database.SqlQueryRaw<TallyRow>(TallySql, param).ToListAsync(ct);
    }

    private static List<TallyResponseItem> AggregateRows(List<TallyRow> rows)
    {
        return rows
            .GroupBy(r => new { r.CategoryId, r.CategoryTitle, r.RequiredGroup })
            .Select(g => new TallyResponseItem(
                g.Key.CategoryId,
                g.Key.CategoryTitle,
                g.Key.RequiredGroup,
                g.Select(r => new TallyCandidateItem(r.CandidateId, r.FullName, r.Votes)).ToList()))
            .ToList();
    }
}
