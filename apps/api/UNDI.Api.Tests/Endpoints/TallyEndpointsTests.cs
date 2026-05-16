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
public sealed class TallyEndpointsTests : IAsyncLifetime
{
    private readonly EndpointsFixture _factory;

    public TallyEndpointsTests(EndpointsFixture factory)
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
    public async Task GetTally_OnlyCountsAcceptedCells()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        await using var ctx = _factory.CreateDbContext();
        var seed = await SeedHelper.SeedElectionWithBallot(ctx);

        // Create 4 cells for the first category, first candidate:
        // 2 accepted, 1 needs_review, 1 rosak
        var ballot = await ctx.Ballots.FindAsync(seed.BallotId);
        ballot.Should().NotBeNull();

        var catId = seed.CategoryIds[0];
        var candId = seed.CandidateIds[0];

        // Accepted cells
        for (int i = 0; i < 2; i++)
        {
            var cell = new BallotCell
            {
                BallotId = ballot!.Id,
                CategoryId = catId,
                RawOcrText = "Candidate 1",
                SuggestedCandidateId = candId,
                Confidence = 0.95m,
                Status = BallotCellStatus.Accepted,
            };
            ctx.BallotCells.Add(cell);
        }

        // NeedsReview cell (should NOT count)
        var reviewCell = new BallotCell
        {
            BallotId = ballot!.Id,
            CategoryId = catId,
            RawOcrText = "Candidate 1",
            SuggestedCandidateId = candId,
            Confidence = 0.75m,
            Status = BallotCellStatus.NeedsReview,
        };
        ctx.BallotCells.Add(reviewCell);

        // Rosak cell (should NOT count)
        var rosakCell = new BallotCell
        {
            BallotId = ballot!.Id,
            CategoryId = catId,
            RawOcrText = "Unknown",
            SuggestedCandidateId = null,
            Confidence = null,
            Status = BallotCellStatus.Rosak,
            RosakReason = RosakReason.NoMatch,
        };
        ctx.BallotCells.Add(rosakCell);

        await ctx.SaveChangesAsync();

        // Act
        var response = await client.GetAsync($"/api/elections/{seed.ElectionId}/tally");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body);

        // Expect: [{ category_id, category_title, candidates: [{ candidate_id, full_name, votes }] }]
        json.RootElement.ValueKind.Should().Be(JsonValueKind.Array);

        var tallyItems = json.RootElement.EnumerateArray().ToList();
        tallyItems.Should().NotBeEmpty();

        // Find the first category in the tally
        var categoryTally = tallyItems.First();
        categoryTally.TryGetProperty("category_id", out var catIdProp).Should().BeTrue();
        categoryTally.TryGetProperty("candidates", out var candidatesList).Should().BeTrue();

        // Find the first candidate's vote count
        var candidateTallyItems = candidatesList.EnumerateArray().ToList();
        var candidateTally = candidateTallyItems.FirstOrDefault(c =>
            c.TryGetProperty("candidate_id", out var candIdInTally) &&
            candIdInTally.GetGuid() == candId);

        candidateTally.TryGetProperty("votes", out var votes).Should().BeTrue();
        votes.GetInt32().Should().Be(2, "only accepted cells should be counted");
    }

    [Fact]
    public async Task GetTally_ReturnsRequiredGroup_PerCategory()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        await using var ctx = _factory.CreateDbContext();

        // Seed election with 2 categories: one with required_group, one without
        var seed = await SeedHelper.SeedElectionWithBallot(ctx, categoryCount: 2, candidateCount: 1);

        // Set category[0] to required_group = "M", leave category[1] as null
        var cat0 = await ctx.Categories.FindAsync(seed.CategoryIds[0]);
        cat0!.RequiredGroup = "M";
        await ctx.SaveChangesAsync();

        // Add one accepted cell for each category so both appear in the tally
        var ballot = await ctx.Ballots.FindAsync(seed.BallotId);
        for (int i = 0; i < 2; i++)
        {
            ctx.BallotCells.Add(new()
            {
                BallotId = ballot!.Id,
                CategoryId = seed.CategoryIds[i],
                RawOcrText = "Candidate 1",
                SuggestedCandidateId = seed.CandidateIds[0],
                Confidence = 0.95m,
                Status = BallotCellStatus.Accepted,
            });
        }
        await ctx.SaveChangesAsync();

        // Act
        var response = await client.GetAsync($"/api/elections/{seed.ElectionId}/tally");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body);
        var tallyItems = json.RootElement.EnumerateArray().ToList();
        tallyItems.Should().HaveCount(2);

        // Category with required_group = "M"
        var catWithGroup = tallyItems.FirstOrDefault(t =>
            t.TryGetProperty("category_id", out var cid) &&
            cid.GetGuid() == seed.CategoryIds[0]);
        catWithGroup.TryGetProperty("required_group", out var rg).Should().BeTrue(
            "required_group must be present in the wire response");
        rg.GetString().Should().Be("M");

        // Category with required_group = null
        var catWithNull = tallyItems.FirstOrDefault(t =>
            t.TryGetProperty("category_id", out var cid) &&
            cid.GetGuid() == seed.CategoryIds[1]);
        catWithNull.TryGetProperty("required_group", out var rgNull).Should().BeTrue(
            "required_group must be present even when null");
        rgNull.ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task GetTally_Returns200_WithCategoryGroups()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");

        await using var ctx = _factory.CreateDbContext();
        var seed = await SeedHelper.SeedElectionWithBallot(ctx, categoryCount: 2, candidateCount: 2);

        // Create accepted cells for all combinations
        var ballot = await ctx.Ballots.FindAsync(seed.BallotId);
        ballot.Should().NotBeNull();

        for (int catIdx = 0; catIdx < 2; catIdx++)
        {
            for (int candIdx = 0; candIdx < 2; candIdx++)
            {
                var cell = new BallotCell
                {
                    BallotId = ballot!.Id,
                    CategoryId = seed.CategoryIds[catIdx],
                    RawOcrText = $"Candidate {candIdx}",
                    SuggestedCandidateId = seed.CandidateIds[candIdx],
                    Confidence = 0.90m,
                    Status = BallotCellStatus.Accepted,
                };
                ctx.BallotCells.Add(cell);
            }
        }
        await ctx.SaveChangesAsync();

        // Act
        var response = await client.GetAsync($"/api/elections/{seed.ElectionId}/tally");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body);

        json.RootElement.ValueKind.Should().Be(JsonValueKind.Array);

        var tallyItems = json.RootElement.EnumerateArray().ToList();
        tallyItems.Should().HaveCount(2, "should have 2 categories");

        // Verify structure of each category
        foreach (var categoryTally in tallyItems)
        {
            categoryTally.TryGetProperty("category_id", out var catId).Should().BeTrue();
            categoryTally.TryGetProperty("category_title", out var catTitle).Should().BeTrue();
            categoryTally.TryGetProperty("candidates", out var candidates).Should().BeTrue();

            catTitle.ValueKind.Should().Be(JsonValueKind.String);

            var candidatesList = candidates.EnumerateArray().ToList();
            candidatesList.Should().NotBeEmpty();

            // Verify candidate structure
            foreach (var candidate in candidatesList)
            {
                candidate.TryGetProperty("candidate_id", out var candId).Should().BeTrue();
                candidate.TryGetProperty("full_name", out var fullName).Should().BeTrue();
                candidate.TryGetProperty("votes", out var voteCount).Should().BeTrue();

                fullName.ValueKind.Should().Be(JsonValueKind.String);
                voteCount.ValueKind.Should().Be(JsonValueKind.Number);
            }
        }
    }
}
