using System.Text;
using UNDI.Api.Endpoints.Dtos;
using UNDI.Api.Persistence;
using UNDI.Api.Services;

namespace UNDI.Api.Endpoints;

/// <summary>
/// Registers tally-related Minimal API endpoints.
/// GET /api/elections/{id}/tally
/// GET /api/elections/{id}/export
/// Tally logic is delegated to ITallyService; endpoint handles HTTP routing + CSV streaming.
/// </summary>
public static class TallyEndpoints
{
    public static IEndpointRouteBuilder MapTallyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").RequireAuthorization();

        group.MapGet("/elections/{id:guid}/tally", GetTally)
            .WithName("GetTally")
            .WithSummary("Get vote tally grouped by category for an election")
            .Produces<List<TallyResponseItem>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/elections/{id:guid}/export", ExportCsv)
            .WithName("ExportTally")
            .WithSummary("Export vote tally as a CSV file")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> GetTally(
        Guid id,
        ApplicationDbContext db,
        ITallyService tallyService,
        CancellationToken ct)
    {
        var election = await db.Elections.FindAsync([id], ct);
        if (election is null)
        {
            return Results.Problem(
                detail: $"Election {id} not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        var result = await tallyService.GetTallyAsync(id, ct);
        return Results.Ok(result);
    }

    private static async Task<IResult> ExportCsv(
        Guid id,
        ApplicationDbContext db,
        ITallyService tallyService,
        CancellationToken ct)
    {
        var election = await db.Elections.FindAsync([id], ct);
        if (election is null)
        {
            return Results.Problem(
                detail: $"Election {id} not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        // Materialise rows before streaming so the DbContext scope is not closed
        // mid-write (ITallyService.StreamRowsAsync is async-enumerable but backed
        // by an EF query that must finish inside the request scope).
        var rows = new List<TallyRow>();
        await foreach (var row in tallyService.StreamRowsAsync(id, ct))
        {
            rows.Add(row);
        }

        return Results.Stream(
            async stream =>
            {
                await using var writer = new StreamWriter(
                    stream,
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                    leaveOpen: true);

                await writer.WriteLineAsync("category_title,candidate_name,votes");
                foreach (var row in rows)
                {
                    // CSV-escape: wrap in quotes and double any internal quotes
                    await writer.WriteLineAsync(
                        $"\"{EscapeCsv(row.CategoryTitle)}\",\"{EscapeCsv(row.FullName)}\",{row.Votes}");
                }
            },
            contentType: "text/csv; charset=utf-8",
            fileDownloadName: $"tally-{id}.csv");
    }

    private static string EscapeCsv(string value) => value.Replace("\"", "\"\"");
}
