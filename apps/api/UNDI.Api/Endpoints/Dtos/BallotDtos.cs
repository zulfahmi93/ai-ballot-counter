namespace UNDI.Api.Endpoints.Dtos;

/// <summary>Response for GET /api/ballots/{id} — ballot with embedded cells.</summary>
public record BallotResponse(
    Guid BallotId,
    Guid ElectionId,
    string Status,
    string ImageUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    List<BallotCellResponse> Cells);

/// <summary>One cell embedded in a BallotResponse.</summary>
public record BallotCellResponse(
    Guid Id,
    Guid BallotId,
    Guid CategoryId,
    string? RawOcrText,
    Guid? SuggestedCandidateId,
    decimal? Confidence,
    string Status,
    string? RosakReason,
    Guid? OverrideCandidateId);

/// <summary>Response body for POST /api/elections/{id}/ballots.</summary>
public record UploadBallotResponse(Guid BallotId);
