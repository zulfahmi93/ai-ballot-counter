using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UNDI.Api.Endpoints.Dtos;
using UNDI.Api.Persistence;
using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Endpoints;

/// <summary>
/// Registers election-related Minimal API endpoints.
/// POST /api/elections
/// GET  /api/elections/{id}
/// POST /api/elections/{id}/categories/bulk
/// GET  /api/elections/{id}/candidates
/// POST /api/elections/{id}/candidates
/// DELETE /api/candidates/{id}
/// </summary>
public static class ElectionEndpoints
{
    public static IEndpointRouteBuilder MapElectionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").RequireAuthorization();

        // POST /api/elections
        group.MapPost("/elections", CreateElection)
            .WithName("CreateElection")
            .WithSummary("Create a new election")
            .Produces<ElectionResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        // GET /api/elections/{id}
        group.MapGet("/elections/{id:guid}", GetElection)
            .WithName("GetElection")
            .WithSummary("Get election details and ballot/cell statistics")
            .Produces<ElectionResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // POST /api/elections/{id}/categories/bulk
        group.MapPost("/elections/{id:guid}/categories/bulk", BulkCreateCategories)
            .WithName("BulkCreateCategories")
            .WithSummary("Bulk-create categories for an election")
            .Produces<BulkCreateCategoriesResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        // GET /api/elections/{id}/candidates
        group.MapGet("/elections/{id:guid}/candidates", ListCandidates)
            .WithName("ListCandidates")
            .WithSummary("List all candidates in an election")
            .Produces<List<CandidateResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // POST /api/elections/{id}/candidates
        group.MapPost("/elections/{id:guid}/candidates", CreateCandidate)
            .WithName("CreateCandidate")
            .WithSummary("Add a candidate to an election")
            .Produces<CandidateResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        // DELETE /api/candidates/{id}
        group.MapDelete("/candidates/{id:guid}", DeleteCandidate)
            .WithName("DeleteCandidate")
            .WithSummary("Delete a candidate by ID")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> CreateElection(
        [FromBody] CreateElectionRequest request,
        ApplicationDbContext db,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["name"] = ["Name is required."],
                },
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        var template = await db.BallotTemplates.FindAsync([request.TemplateId], ct);
        if (template is null)
        {
            return Results.Problem(
                detail: $"Template {request.TemplateId} not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        if (!Enum.TryParse<UNDI.Api.Persistence.Enums.GroupPolicy>(
                request.GroupPolicy,
                ignoreCase: true,
                out var policy))
        {
            return Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["group_policy"] = ["Must be 'strict' or 'permissive'."],
                },
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        var election = new Election
        {
            OrgId = template.OrgId ?? Guid.Empty,
            TemplateId = template.Id,
            Name = request.Name,
            Status = UNDI.Api.Persistence.Enums.ElectionStatus.Draft,
            GroupPolicy = policy,
        };

        db.Elections.Add(election);
        await db.SaveChangesAsync(ct);

        var response = MapElectionResponse(election, new ElectionStatsResponse(0, 0, 0, 0, 0, 0, 0, 0, 0));
        return Results.Created($"/api/elections/{election.Id}", response);
    }

    private static async Task<IResult> GetElection(
        Guid id,
        ApplicationDbContext db,
        CancellationToken ct)
    {
        var election = await db.Elections.FindAsync([id], ct);
        if (election is null)
        {
            return Results.Problem(
                detail: $"Election {id} not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        // Load ballot status counts
        var allBallots = await db.Ballots
            .Where(b => b.ElectionId == id)
            .Select(b => b.Status)
            .ToListAsync(ct);

        var totalBallots = allBallots.Count;
        var queued = allBallots.Count(s => s == UNDI.Api.Persistence.Enums.BallotStatus.Queued);
        var processing = allBallots.Count(s => s == UNDI.Api.Persistence.Enums.BallotStatus.Processing);
        var done = allBallots.Count(s => s == UNDI.Api.Persistence.Enums.BallotStatus.Done);
        var error = allBallots.Count(s => s == UNDI.Api.Persistence.Enums.BallotStatus.Error);

        // Cell stats: join via ballots
        var cellStatuses = await db.BallotCells
            .Where(bc => db.Ballots.Any(b => b.Id == bc.BallotId && b.ElectionId == id))
            .Select(bc => bc.Status)
            .ToListAsync(ct);

        var totalCells = cellStatuses.Count;
        var accepted = cellStatuses.Count(s => s == UNDI.Api.Persistence.Enums.BallotCellStatus.Accepted);
        var needsReview = cellStatuses.Count(s => s == UNDI.Api.Persistence.Enums.BallotCellStatus.NeedsReview);
        var rosak = cellStatuses.Count(s => s == UNDI.Api.Persistence.Enums.BallotCellStatus.Rosak);

        var stats = new ElectionStatsResponse(
            totalBallots, queued, processing, done, error,
            totalCells, accepted, needsReview, rosak);

        return Results.Ok(MapElectionResponse(election, stats));
    }

    private static async Task<IResult> BulkCreateCategories(
        Guid id,
        [FromBody] BulkCreateCategoriesRequest request,
        ApplicationDbContext db,
        CancellationToken ct)
    {
        var election = await db.Elections.FindAsync([id], ct);
        if (election is null)
        {
            return Results.Problem(
                detail: $"Election {id} not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        var categories = request.Categories;

        // Validate: empty list
        if (categories is null || categories.Count == 0)
        {
            return Results.Problem(
                title: "Validation Error",
                detail: "Validation failed.",
                statusCode: StatusCodes.Status422UnprocessableEntity,
                extensions: new Dictionary<string, object?>
                {
                    ["errors"] = new[]
                    {
                        new { index = -1, field = "categories", message = "must contain at least one category" },
                    },
                });
        }

        // Per-row validation
        var errors = new List<object>();

        for (int i = 0; i < categories.Count; i++)
        {
            var cat = categories[i];
            if (string.IsNullOrWhiteSpace(cat.Title))
            {
                errors.Add(new { index = i, field = "title", message = "title is required" });
            }
            else if (cat.Title.Length > 200)
            {
                errors.Add(new { index = i, field = "title", message = "title must not exceed 200 characters" });
            }

            if (cat.RequiredGroup is not null && cat.RequiredGroup.Length > 100)
            {
                errors.Add(new { index = i, field = "required_group", message = "required_group must not exceed 100 characters" });
            }
        }

        // Duplicate display_order check
        var orderGroups = categories
            .Select((c, i) => new { c.DisplayOrder, Index = i })
            .GroupBy(x => x.DisplayOrder)
            .Where(g => g.Count() > 1)
            .ToList();

        foreach (var group in orderGroups)
        {
            foreach (var entry in group)
            {
                errors.Add(new { index = entry.Index, field = "display_order", message = $"display_order {group.Key} is duplicated" });
            }
        }

        if (errors.Count > 0)
        {
            return Results.Problem(
                title: "Validation Error",
                detail: "One or more validation errors occurred.",
                statusCode: StatusCodes.Status422UnprocessableEntity,
                extensions: new Dictionary<string, object?>
                {
                    ["errors"] = errors,
                });
        }

        // All-or-nothing insert in one transaction (EF SaveChanges is already transactional)
        var createdIds = new List<Guid>();
        foreach (var item in categories)
        {
            var category = new Category
            {
                TemplateId = election.TemplateId,
                Title = item.Title!,
                RequiredGroup = item.RequiredGroup,
                DisplayOrder = item.DisplayOrder,
                Required = item.Required,
            };
            db.Categories.Add(category);
            createdIds.Add(category.Id);
        }

        await db.SaveChangesAsync(ct);

        return Results.Created(
            $"/api/elections/{id}/categories",
            new BulkCreateCategoriesResponse(createdIds));
    }

    private static async Task<IResult> ListCandidates(
        Guid id,
        ApplicationDbContext db,
        CancellationToken ct)
    {
        var election = await db.Elections.FindAsync([id], ct);
        if (election is null)
        {
            return Results.Problem(
                detail: $"Election {id} not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        var candidates = await db.Candidates
            .Where(c => c.ElectionId == id)
            .OrderBy(c => c.FullName)
            .Select(c => new CandidateResponse(c.Id, c.FullName, c.Groups, c.Aliases))
            .ToListAsync(ct);

        return Results.Ok(candidates);
    }

    private static async Task<IResult> CreateCandidate(
        Guid id,
        [FromBody] CreateCandidateRequest request,
        ApplicationDbContext db,
        CancellationToken ct)
    {
        var election = await db.Elections.FindAsync([id], ct);
        if (election is null)
        {
            return Results.Problem(
                detail: $"Election {id} not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        if (string.IsNullOrWhiteSpace(request.FullName))
        {
            return Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["full_name"] = ["full_name is required."],
                },
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        var candidate = new Candidate
        {
            ElectionId = id,
            FullName = request.FullName,
            Groups = request.Groups ?? [],
            Aliases = request.Aliases ?? [],
        };

        db.Candidates.Add(candidate);
        await db.SaveChangesAsync(ct);

        return Results.Created(
            $"/api/candidates/{candidate.Id}",
            new CandidateResponse(candidate.Id, candidate.FullName, candidate.Groups, candidate.Aliases));
    }

    private static async Task<IResult> DeleteCandidate(
        Guid id,
        ApplicationDbContext db,
        CancellationToken ct)
    {
        var candidate = await db.Candidates.FindAsync([id], ct);
        if (candidate is null)
        {
            return Results.Problem(
                detail: $"Candidate {id} not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        db.Candidates.Remove(candidate);
        await db.SaveChangesAsync(ct);

        return Results.NoContent();
    }

    private static ElectionResponse MapElectionResponse(Election e, ElectionStatsResponse stats)
        => new(e.Id, e.Name, e.Status.ToString(), e.GroupPolicy.ToString(), stats);
}
