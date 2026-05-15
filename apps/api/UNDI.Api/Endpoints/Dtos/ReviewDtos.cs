namespace UNDI.Api.Endpoints.Dtos;

/// <summary>Response for GET /api/elections/{id}/review (paginated NeedsReview cells).</summary>
public record ReviewResponse(
    List<ReviewCellItem> Items,
    string? NextCursor,
    int Limit);

/// <summary>One NeedsReview cell with top-3 match candidates.</summary>
public record ReviewCellItem(
    Guid CellId,
    Guid BallotId,
    Guid CategoryId,
    string CategoryTitle,
    string? RawOcrText,
    Guid? SuggestedCandidateId,
    decimal? Confidence,
    string Status,
    DateTimeOffset UpdatedAt,
    List<ReviewCandidateSuggestion> TopCandidates);

/// <summary>A candidate suggestion shown to the reviewer.</summary>
public record ReviewCandidateSuggestion(
    Guid CandidateId,
    string FullName,
    decimal Score);
