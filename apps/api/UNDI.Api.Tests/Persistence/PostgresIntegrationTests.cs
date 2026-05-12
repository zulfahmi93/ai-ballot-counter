using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UNDI.Api.Persistence;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Tests.Persistence;

/// <summary>
/// Integration tests that require a live Postgres container.
/// Each test class resets the database via Respawn so tests are isolated.
/// </summary>
[Collection(nameof(PostgresCollection))]
public sealed class PostgresIntegrationTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture;

    public PostgresIntegrationTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync() => await _fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // ------------------------------------------------------------------
    // Helper: seed the minimum FK chain required for most tests
    //   Organisation → BallotTemplate → Election → (Candidate | Category)
    // ------------------------------------------------------------------

    private static async Task<(Organisation org, BallotTemplate template, Election election)>
        SeedElectionAsync(ApplicationDbContext ctx)
    {
        var org = new Organisation { Name = "Test Org" };
        ctx.Organisations.Add(org);

        var template = new BallotTemplate
        {
            Organisation = org,
            Name = "Test Template",
        };
        ctx.BallotTemplates.Add(template);

        var election = new Election
        {
            Organisation = org,
            Template = template,
            Name = "Test Election",
            Status = ElectionStatus.Draft,
            GroupPolicy = GroupPolicy.Strict,
        };
        ctx.Elections.Add(election);

        await ctx.SaveChangesAsync();
        return (org, template, election);
    }

    private static async Task<Category> SeedCategoryAsync(
        ApplicationDbContext ctx,
        BallotTemplate template,
        string? requiredGroup = null,
        int displayOrder = 1)
    {
        var category = new Category
        {
            Template = template,
            Title = $"Category-{Guid.NewGuid():N}",
            RequiredGroup = requiredGroup,
            DisplayOrder = displayOrder,
            Required = true,
        };
        ctx.Categories.Add(category);
        await ctx.SaveChangesAsync();
        return category;
    }

    // ------------------------------------------------------------------
    // Candidate — text[] round-trips
    // ------------------------------------------------------------------

    [Fact]
    public async Task Candidate_GroupsRoundtrip_PreservesArrayContents()
    {
        await using var ctx = _fixture.CreateDbContext();
        var (_, _, election) = await SeedElectionAsync(ctx);

        var candidate = new Candidate
        {
            Election = election,
            FullName = "Ahmad Sedan",
            Groups = ["Sedan", "Crossover"],
            Aliases = [],
        };
        ctx.Candidates.Add(candidate);
        await ctx.SaveChangesAsync();

        await using var ctx2 = _fixture.CreateDbContext();
        var fetched = await ctx2.Candidates.FindAsync(candidate.Id);

        fetched.Should().NotBeNull();
        fetched!.Groups.Should().BeEquivalentTo(["Sedan", "Crossover"],
            options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task Candidate_EmptyGroups_Roundtrip()
    {
        await using var ctx = _fixture.CreateDbContext();
        var (_, _, election) = await SeedElectionAsync(ctx);

        var candidate = new Candidate
        {
            Election = election,
            FullName = "Universal Candidate",
            Groups = [],
            Aliases = [],
        };
        ctx.Candidates.Add(candidate);
        await ctx.SaveChangesAsync();

        await using var ctx2 = _fixture.CreateDbContext();
        var fetched = await ctx2.Candidates.FindAsync(candidate.Id);

        fetched!.Groups.Should().BeEmpty();
    }

    [Fact]
    public async Task Category_NullRequiredGroup_Roundtrip()
    {
        await using var ctx = _fixture.CreateDbContext();
        var (_, template, _) = await SeedElectionAsync(ctx);
        var category = await SeedCategoryAsync(ctx, template, requiredGroup: null);

        await using var ctx2 = _fixture.CreateDbContext();
        var fetched = await ctx2.Categories.FindAsync(category.Id);

        fetched!.RequiredGroup.Should().BeNull();
    }

    // ------------------------------------------------------------------
    // BallotCell — enum round-trips via raw SQL column verification
    // ------------------------------------------------------------------

    private async Task<(BallotCell cell, Ballot ballot)> SeedBallotCellAsync(
        ApplicationDbContext ctx,
        Election election,
        Category category,
        BallotCellStatus status,
        RosakReason? rosakReason = null)
    {
        var ballot = new Ballot
        {
            Election = election,
            ImageUrl = "https://example.com/ballot.jpeg",
            Status = BallotStatus.Queued,
        };
        ctx.Ballots.Add(ballot);

        var cell = new BallotCell
        {
            Ballot = ballot,
            Category = category,
            Status = status,
            RosakReason = rosakReason,
        };
        ctx.BallotCells.Add(cell);
        await ctx.SaveChangesAsync();

        return (cell, ballot);
    }

    [Fact]
    public async Task BallotCell_Status_RoundtripsAsString()
    {
        await using var ctx = _fixture.CreateDbContext();
        var (_, template, election) = await SeedElectionAsync(ctx);
        var category = await SeedCategoryAsync(ctx, template);
        var (cell, _) = await SeedBallotCellAsync(ctx, election, category, BallotCellStatus.NeedsReview);

        // Verify raw column value is snake_case string, not an integer
        await using var conn = new NpgsqlConnection(_fixture.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT status FROM ballot_cells WHERE id = '{cell.Id}'";
        var rawValue = (string)(await cmd.ExecuteScalarAsync())!;

        rawValue.Should().Be("needs_review",
            because: "the enum-to-string converter must write the snake_case DB value");

        // Also verify EF re-reads the enum correctly
        await using var ctx2 = _fixture.CreateDbContext();
        var fetched = await ctx2.BallotCells.FindAsync(cell.Id);
        fetched!.Status.Should().Be(BallotCellStatus.NeedsReview);
    }

    [Fact]
    public async Task BallotCell_RosakReason_RoundtripsAsString()
    {
        await using var ctx = _fixture.CreateDbContext();
        var (_, template, election) = await SeedElectionAsync(ctx);
        var category = await SeedCategoryAsync(ctx, template);
        var (cell, _) = await SeedBallotCellAsync(
            ctx, election, category,
            BallotCellStatus.Rosak,
            rosakReason: RosakReason.GroupViolation);

        // Verify raw DB column
        await using var conn = new NpgsqlConnection(_fixture.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT rosak_reason FROM ballot_cells WHERE id = '{cell.Id}'";
        var rawValue = (string)(await cmd.ExecuteScalarAsync())!;

        rawValue.Should().Be("group_violation");

        // EF re-read
        await using var ctx2 = _fixture.CreateDbContext();
        var fetched = await ctx2.BallotCells.FindAsync(cell.Id);
        fetched!.RosakReason.Should().Be(RosakReason.GroupViolation);
    }

    // ------------------------------------------------------------------
    // Candidate — updated_at trigger fires on update
    // ------------------------------------------------------------------

    [Fact]
    public async Task Candidate_UpdatedAt_AdvancesOnUpdate()
    {
        await using var ctx = _fixture.CreateDbContext();
        var (_, _, election) = await SeedElectionAsync(ctx);

        var candidate = new Candidate
        {
            Election = election,
            FullName = "Before Update",
            Groups = [],
            Aliases = [],
        };
        ctx.Candidates.Add(candidate);
        await ctx.SaveChangesAsync();

        var insertedAt = candidate.UpdatedAt;

        // Small delay so clock_timestamp() is guaranteed to advance
        await Task.Delay(20);

        // Update using a fresh context to avoid EF tracking the old value
        await using var ctx2 = _fixture.CreateDbContext();
        var toUpdate = await ctx2.Candidates.FindAsync(candidate.Id);
        toUpdate!.FullName = "After Update";
        await ctx2.SaveChangesAsync();

        // Re-fetch to read the trigger-updated value
        await using var ctx3 = _fixture.CreateDbContext();
        var updated = await ctx3.Candidates.FindAsync(candidate.Id);

        updated!.UpdatedAt.Should().BeAfter(insertedAt,
            because: "the set_candidates_updated_at trigger uses clock_timestamp() " +
                     "and must advance updated_at on every UPDATE");
    }

    // ------------------------------------------------------------------
    // Confidence — numeric(4,3) round-trip
    // ------------------------------------------------------------------

    [Fact]
    public async Task Confidence_Roundtrip_0875()
    {
        await using var ctx = _fixture.CreateDbContext();
        var (_, template, election) = await SeedElectionAsync(ctx);
        var category = await SeedCategoryAsync(ctx, template);

        var ballot = new Ballot
        {
            Election = election,
            ImageUrl = "https://example.com/ballot2.jpeg",
            Status = BallotStatus.Queued,
        };
        ctx.Ballots.Add(ballot);

        var cell = new BallotCell
        {
            Ballot = ballot,
            Category = category,
            Status = BallotCellStatus.Accepted,
            Confidence = 0.875m,
        };
        ctx.BallotCells.Add(cell);
        await ctx.SaveChangesAsync();

        await using var ctx2 = _fixture.CreateDbContext();
        var fetched = await ctx2.BallotCells.FindAsync(cell.Id);

        fetched!.Confidence.Should().Be(0.875m,
            because: "numeric(4,3) has exactly 3 decimal digits of precision");
    }
}
