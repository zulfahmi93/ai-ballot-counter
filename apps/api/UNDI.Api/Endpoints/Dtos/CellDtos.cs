namespace UNDI.Api.Endpoints.Dtos;

/// <summary>Request body for PATCH /api/cells/{id}.</summary>
public record PatchCellRequest(string Action, Guid? CandidateId);

/// <summary>Validation error entry used in ProblemDetails extensions.</summary>
public record ValidationError(int Index, string Field, string Message);
