using Microsoft.EntityFrameworkCore;
using UNDI.Api.Endpoints.Dtos;
using UNDI.Api.Matching;
using UNDI.Api.Persistence;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Endpoints;

/// <summary>
/// Registers review-related Minimal API endpoints.
/// GET /api/elections/{id}/review — paginated NeedsReview cells with top-3 candidates.
/// </summary>
public static class ReviewEndpoints
{
    public static IEndpointRouteBuilder MapReviewEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").RequireAuthorization();

        group.MapGet("/elections/{id:guid}/review", GetReview)
            .WithName("GetReview")
            .WithSummary("Get paginated NeedsReview cells with top-3 candidate suggestions")
            .Produces<ReviewResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> GetReview(
        Guid id,
        ApplicationDbContext db,
        IMatcher matcher,
        string? cursor,
        int limit,
        CancellationToken ct)
    {
        // Clamp limit
        if (limit <= 0) limit = 50;
        if (limit > 200) limit = 200;

        var election = await db.Elections.FindAsync([id], ct);
        if (election is null)
        {
            return Results.Problem(
                detail: $"Election {id} not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        // Load all candidates for this election (for top-3 matching)
        var allCandidates = await db.Candidates
            .AsNoTracking()
            .Where(c => c.ElectionId == id)
            .ToListAsync(ct);

        // Load categories for this election's template (to get titles)
        var categories = await db.Categories
            .AsNoTracking()
            .Where(c => c.TemplateId == election.TemplateId)
            .ToDictionaryAsync(c => c.Id, ct);

        // Keyset pagination on (updated_at desc, id desc)
        // Cursor format: "{updated_at_ticks}_{id}"
        DateTimeOffset? cursorUpdatedAt = null;
        Guid? cursorId = null;

        if (!string.IsNullOrEmpty(cursor))
        {
            var parts = cursor.Split('_', 2);
            if (parts.Length == 2
                && long.TryParse(parts[0], out var ticks)
                && Guid.TryParse(parts[1], out var parsedCursorId))
            {
                cursorUpdatedAt = new DateTimeOffset(ticks, TimeSpan.Zero);
                cursorId = parsedCursorId;
            }
        }

        // NeedsReview cells for this election, keyset paged
        var ballotIds = await db.Ballots
            .Where(b => b.ElectionId == id)
            .Select(b => b.Id)
            .ToListAsync(ct);

        var query = db.BallotCells
            .AsNoTracking()
            .Where(bc => ballotIds.Contains(bc.BallotId) && bc.Status == BallotCellStatus.NeedsReview);

        if (cursorUpdatedAt.HasValue && cursorId.HasValue)
        {
            query = query.Where(bc =>
                bc.UpdatedAt < cursorUpdatedAt.Value
                || (bc.UpdatedAt == cursorUpdatedAt.Value && bc.Id.CompareTo(cursorId.Value) < 0));
        }

        var cells = await query
            .OrderByDescending(bc => bc.UpdatedAt)
            .ThenByDescending(bc => bc.Id)
            .Take(limit + 1)
            .ToListAsync(ct);

        var hasMore = cells.Count > limit;
        if (hasMore) cells = cells.Take(limit).ToList();

        // Build per-category roster indexes
        var categoryRosters = new Dictionary<Guid, RosterIndex>();

        var items = cells.Select(cell =>
        {
            categories.TryGetValue(cell.CategoryId, out var category);

            // Build or reuse RosterIndex for this category
            if (!categoryRosters.TryGetValue(cell.CategoryId, out var index))
            {
                // For the review endpoint, use all candidates (permissive — election.GroupPolicy is respected by BallotProcessingService already)
                var eligible = allCandidates
                    .Where(c => category is null
                        || category.RequiredGroup is null
                        || (c.Groups?.Length == 0 || (c.Groups?.Contains(category.RequiredGroup) ?? false)))
                    .ToList();

                index = RosterIndex.Build(eligible);
                categoryRosters[cell.CategoryId] = index;
            }

            // Get top-3 candidates from matcher
            List<ReviewCandidateSuggestion> topCandidates = [];
            if (!string.IsNullOrEmpty(cell.RawOcrText))
            {
                var matchResult = matcher.Match(cell.RawOcrText, index);
                topCandidates = matchResult.TopCandidates
                    .Take(3)
                    .Select(tc => new ReviewCandidateSuggestion(tc.CandidateId, tc.MatchedName ?? string.Empty, tc.Confidence))
                    .ToList();

                // If we have a primary match and no top candidates, include the primary as top-1
                if (topCandidates.Count == 0 && matchResult.CandidateId.HasValue)
                {
                    topCandidates.Add(new ReviewCandidateSuggestion(
                        matchResult.CandidateId.Value,
                        matchResult.MatchedName ?? string.Empty,
                        matchResult.Confidence));
                }
            }

            return new ReviewCellItem(
                cell.Id,
                cell.BallotId,
                cell.CategoryId,
                category?.Title ?? string.Empty,
                cell.RawOcrText,
                cell.SuggestedCandidateId,
                cell.Confidence,
                cell.Status.ToString(),
                cell.UpdatedAt,
                topCandidates);
        }).ToList();

        string? nextCursor = null;
        if (hasMore && items.Count > 0)
        {
            var last = cells[^1];
            nextCursor = $"{last.UpdatedAt.Ticks}_{last.Id}";
        }

        return Results.Ok(new ReviewResponse(items, nextCursor, limit));
    }
}
