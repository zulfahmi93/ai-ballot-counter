using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UNDI.Api.Endpoints.Dtos;
using UNDI.Api.Persistence;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Endpoints;

/// <summary>
/// Registers cell-related Minimal API endpoints.
/// PATCH /api/cells/{id}
/// </summary>
public static class CellEndpoints
{
    public static IEndpointRouteBuilder MapCellEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").RequireAuthorization();

        group.MapPatch("/cells/{id:guid}", PatchCell)
            .WithName("PatchCell")
            .WithSummary("Accept, override, confirm-rosak, or review-accept a ballot cell")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }

    private static async Task<IResult> PatchCell(
        Guid id,
        [FromBody] PatchCellRequest request,
        ApplicationDbContext db,
        HttpContext httpContext,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        // Static class cannot be used as ILogger<T> type argument; create via factory.
        var logger = loggerFactory.CreateLogger(nameof(CellEndpoints));
        return await PatchCellCore(id, request, db, httpContext, logger, ct);
    }

    private static async Task<IResult> PatchCellCore(
        Guid id,
        PatchCellRequest request,
        ApplicationDbContext db,
        HttpContext httpContext,
        ILogger logger,
        CancellationToken ct)
    {
        var cell = await db.BallotCells.FindAsync([id], ct);
        if (cell is null)
        {
            return Results.Problem(
                detail: $"BallotCell {id} not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        // Parse actor from JWT sub claim.
        // actorId is only set if a matching profile row exists; FK = profiles(id).
        var subClaim = httpContext.User.FindFirstValue("sub");
        Guid? actorId = null;
        if (Guid.TryParse(subClaim, out var parsedActor))
        {
            var profileExists = await db.Profiles.AnyAsync(p => p.Id == parsedActor, ct);
            if (profileExists)
            {
                actorId = parsedActor;
            }
            else
            {
                logger.LogDebug(
                    "JWT sub {Sub} parsed as Guid but no matching profile row found; actorId set to null for cell {CellId}.",
                    subClaim, id);
            }
        }

        switch (request.Action?.ToLowerInvariant())
        {
            case "accept":
            {
                // "accept" = human reviewer pressing Accept on a cell (bulk one-click flow).
                // Distinct from "review_accept" (review-queue's Accept-top-suggestion flow)
                // at the UX layer; both write ReviewAccepted at the audit-log level.
                // AutoAccepted is reserved for BallotProcessingService (OCR pipeline only).
                if (cell.Status == BallotCellStatus.Accepted)
                {
                    return Results.Problem(
                        title: "Validation Error",
                        detail: "Cell is already accepted.",
                        statusCode: StatusCodes.Status422UnprocessableEntity);
                }

                cell.Status = BallotCellStatus.Accepted;

                var audit = new AuditLog
                {
                    CellId = cell.Id,
                    ActorId = actorId,
                    Action = AuditAction.ReviewAccepted,
                    CreatedAt = DateTimeOffset.UtcNow,
                };
                db.AuditLogs.Add(audit);
                await db.SaveChangesAsync(ct);
                return Results.NoContent();
            }

            case "override":
            {
                if (request.CandidateId is null)
                {
                    return Results.Problem(
                        title: "Validation Error",
                        detail: "candidate_id is required for override action.",
                        statusCode: StatusCodes.Status422UnprocessableEntity);
                }

                // Verify candidate belongs to the same election as the cell's ballot
                var ballot = await db.Ballots.FindAsync([cell.BallotId], ct);
                if (ballot is null)
                {
                    return Results.Problem(
                        detail: "Associated ballot not found.",
                        statusCode: StatusCodes.Status404NotFound);
                }

                var candidate = await db.Candidates
                    .FirstOrDefaultAsync(c => c.Id == request.CandidateId.Value && c.ElectionId == ballot.ElectionId, ct);

                if (candidate is null)
                {
                    return Results.Problem(
                        title: "Validation Error",
                        detail: $"Candidate {request.CandidateId} not found in election {ballot.ElectionId}.",
                        statusCode: StatusCodes.Status422UnprocessableEntity);
                }

                cell.Status = BallotCellStatus.Accepted;
                cell.OverrideCandidateId = request.CandidateId.Value;
                cell.OverrideBy = actorId;
                cell.OverrideAt = DateTimeOffset.UtcNow;

                var audit = new AuditLog
                {
                    CellId = cell.Id,
                    ActorId = actorId,
                    Action = AuditAction.Overridden,
                    FromCandidateId = cell.SuggestedCandidateId,
                    ToCandidateId = request.CandidateId.Value,
                    CreatedAt = DateTimeOffset.UtcNow,
                };
                db.AuditLogs.Add(audit);
                await db.SaveChangesAsync(ct);
                return Results.NoContent();
            }

            case "confirm_rosak":
            {
                if (cell.RosakReason is null)
                {
                    return Results.Problem(
                        title: "Validation Error",
                        detail: "Cell was not flagged as rosak by OCR (rosak_reason is null).",
                        statusCode: StatusCodes.Status422UnprocessableEntity);
                }

                cell.Status = BallotCellStatus.Rosak;

                var audit = new AuditLog
                {
                    CellId = cell.Id,
                    ActorId = actorId,
                    Action = AuditAction.ConfirmedRosak,
                    CreatedAt = DateTimeOffset.UtcNow,
                };
                db.AuditLogs.Add(audit);
                await db.SaveChangesAsync(ct);
                return Results.NoContent();
            }

            case "review_accept":
            {
                if (cell.Status == BallotCellStatus.Accepted)
                {
                    return Results.Problem(
                        title: "Validation Error",
                        detail: "Cell is already accepted.",
                        statusCode: StatusCodes.Status422UnprocessableEntity);
                }

                cell.Status = BallotCellStatus.Accepted;

                var audit = new AuditLog
                {
                    CellId = cell.Id,
                    ActorId = actorId,
                    Action = AuditAction.ReviewAccepted,
                    CreatedAt = DateTimeOffset.UtcNow,
                };
                db.AuditLogs.Add(audit);
                await db.SaveChangesAsync(ct);
                return Results.NoContent();
            }

            default:
                return Results.Problem(
                    title: "Validation Error",
                    detail: $"Unknown action '{request.Action}'. Valid: accept, override, confirm_rosak, review_accept.",
                    statusCode: StatusCodes.Status422UnprocessableEntity);
        }
    }
}
