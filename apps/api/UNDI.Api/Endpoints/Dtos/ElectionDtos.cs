namespace UNDI.Api.Endpoints.Dtos;

/// <summary>Request body for POST /api/elections.</summary>
public record CreateElectionRequest(Guid TemplateId, string Name, string GroupPolicy);

/// <summary>Response for GET/POST /api/elections/{id}.</summary>
public record ElectionResponse(
    Guid ElectionId,
    string Name,
    string Status,
    string GroupPolicy,
    ElectionStatsResponse Stats);

/// <summary>Election aggregate statistics embedded in ElectionResponse.</summary>
public record ElectionStatsResponse(
    int TotalBallots,
    int QueuedBallots,
    int ProcessingBallots,
    int DoneBallots,
    int ErrorBallots,
    int TotalCells,
    int AcceptedCells,
    int NeedsReviewCells,
    int RosakCells);

/// <summary>Request body for POST /api/elections/{id}/categories/bulk.</summary>
public record BulkCreateCategoriesRequest(List<CategoryItemRequest>? Categories);

/// <summary>One row in a BulkCreateCategoriesRequest.</summary>
public record CategoryItemRequest(
    string? Title,
    string? RequiredGroup,
    int DisplayOrder,
    bool Required);

/// <summary>Response for POST /api/elections/{id}/categories/bulk.</summary>
public record BulkCreateCategoriesResponse(List<Guid> CategoryIds);

/// <summary>Request body for POST /api/elections/{id}/candidates.</summary>
public record CreateCandidateRequest(string FullName, string[]? Groups, string[]? Aliases);

/// <summary>
/// Response shape for a single candidate.
/// Returned by GET /api/elections/{id}/candidates (as array) and
/// POST /api/elections/{id}/candidates (single, on 201). Phase 4.3 frontend
/// seeds its TanStack Query cache from these payloads, so the create response
/// must carry the full row, not just the id.
/// </summary>
public record CandidateResponse(
    Guid CandidateId,
    string FullName,
    string[] Groups,
    string[] Aliases);
