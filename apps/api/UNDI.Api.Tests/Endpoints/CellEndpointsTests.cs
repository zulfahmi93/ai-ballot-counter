using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using UNDI.Api.Persistence;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;
using UNDI.Api.Tests.Endpoints.Helpers;

namespace UNDI.Api.Tests.Endpoints;

[Collection(nameof(EndpointsCollection))]
public sealed class CellEndpointsTests : IAsyncLifetime
{
    private readonly EndpointsFixture _factory;

    public CellEndpointsTests(EndpointsFixture factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync()
    {
        await _factory.ResetDatabaseAsync();
    }

    public async Task DisposeAsync()
    {
        // Fixture cleanup handled by collection
        await Task.CompletedTask;
    }

    [Fact]
    public async Task PatchCell_Accept_Returns204()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        await using var ctx = _factory.CreateDbContext();
        var seed = await SeedHelper.SeedElectionWithBallot(ctx);

        // Create a cell in NeedsReview status
        var cell = new BallotCell
        {
            BallotId = seed.BallotId,
            CategoryId = seed.CategoryIds[0],
            RawOcrText = "Alice",
            SuggestedCandidateId = seed.CandidateIds[0],
            Confidence = 0.95m,
            Status = BallotCellStatus.NeedsReview,
        };
        ctx.BallotCells.Add(cell);
        await ctx.SaveChangesAsync();

        var request = new { action = "accept" };

        // Act
        var response = await client.PatchAsJsonAsync(
            $"/api/cells/{cell.Id}",
            request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Detach so FindAsync re-queries the DB (endpoint ran in a separate DI scope).
        ctx.Entry(cell).State = Microsoft.EntityFrameworkCore.EntityState.Detached;

        // Verify cell status changed to Accepted
        var updatedCell = await ctx.BallotCells.FindAsync(cell.Id);
        updatedCell.Should().NotBeNull();
        updatedCell!.Status.Should().Be(BallotCellStatus.Accepted);

        // Verify audit_log entry was created
        var auditEntry = await ctx.AuditLogs
            .Where(a => a.CellId == cell.Id)
            .FirstOrDefaultAsync();
        auditEntry.Should().NotBeNull();
        // "accept" via REST API is a human reviewer action → ReviewAccepted.
        // AutoAccepted is reserved for the OCR pipeline (BallotProcessingService only).
        auditEntry!.Action.Should().Be(AuditAction.ReviewAccepted);
    }

    [Fact]
    public async Task PatchCell_UnknownId_Returns404()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        var unknownId = Guid.NewGuid();
        var request = new { action = "accept" };

        // Act
        var response = await client.PatchAsJsonAsync(
            $"/api/cells/{unknownId}",
            request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body);

        json.RootElement.TryGetProperty("status", out var status).Should().BeTrue();
        status.GetInt32().Should().Be(404);
    }
}
