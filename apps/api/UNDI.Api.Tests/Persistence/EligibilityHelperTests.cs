using FluentAssertions;
using UNDI.Api.Persistence;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Tests.Persistence;

/// <summary>
/// Integration tests for ApplicationDbContext.GetEligibleCandidatesAsync.
/// Helper signature (locked by architect):
///   Task&lt;List&lt;Candidate&gt;&gt; GetEligibleCandidatesAsync(
///       Guid categoryId, Guid electionId, GroupPolicy policy)
///
/// Fixture: 1 election, 2 categories (Sedan + SUV), 6 candidates:
///   3 with Groups=["Sedan"]
///   2 with Groups=["SUV"]
///   1 with Groups=[]  (eligible for all categories)
/// </summary>
[Collection(nameof(PostgresCollection))]
public sealed class EligibilityHelperTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture;

    // Seeded IDs, populated in InitializeAsync
    private Guid _electionId;
    private Guid _sedanCategoryId;
    private Guid _suvCategoryId;
    private Guid _unrestrictedCategoryId; // required_group = null

    public EligibilityHelperTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await _fixture.ResetAsync();

        await using var ctx = _fixture.CreateDbContext();

        var org = new Organisation { Name = "Eligibility Test Org" };
        ctx.Organisations.Add(org);

        var template = new BallotTemplate
        {
            Organisation = org,
            Name = "Eligibility Template",
        };
        ctx.BallotTemplates.Add(template);

        var election = new Election
        {
            Organisation = org,
            Template = template,
            Name = "Eligibility Election",
            Status = ElectionStatus.Draft,
            GroupPolicy = GroupPolicy.Strict,
        };
        ctx.Elections.Add(election);

        // Categories
        var sedanCategory = new Category
        {
            Template = template,
            Title = "Best Sedan",
            RequiredGroup = "Sedan",
            DisplayOrder = 1,
            Required = true,
        };
        ctx.Categories.Add(sedanCategory);

        var suvCategory = new Category
        {
            Template = template,
            Title = "Best SUV",
            RequiredGroup = "SUV",
            DisplayOrder = 2,
            Required = true,
        };
        ctx.Categories.Add(suvCategory);

        var unrestrictedCategory = new Category
        {
            Template = template,
            Title = "Best Overall",
            RequiredGroup = null,
            DisplayOrder = 3,
            Required = true,
        };
        ctx.Categories.Add(unrestrictedCategory);

        // Candidates
        for (var i = 1; i <= 3; i++)
        {
            ctx.Candidates.Add(new Candidate
            {
                Election = election,
                FullName = $"Sedan Candidate {i}",
                Groups = ["Sedan"],
                Aliases = [],
            });
        }

        for (var i = 1; i <= 2; i++)
        {
            ctx.Candidates.Add(new Candidate
            {
                Election = election,
                FullName = $"SUV Candidate {i}",
                Groups = ["SUV"],
                Aliases = [],
            });
        }

        // 1 candidate with empty groups — eligible for every category
        ctx.Candidates.Add(new Candidate
        {
            Election = election,
            FullName = "Universal Candidate",
            Groups = [],
            Aliases = [],
        });

        await ctx.SaveChangesAsync();

        _electionId = election.Id;
        _sedanCategoryId = sedanCategory.Id;
        _suvCategoryId = suvCategory.Id;
        _unrestrictedCategoryId = unrestrictedCategory.Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ------------------------------------------------------------------
    // Strict mode — only eligible candidates returned
    // ------------------------------------------------------------------

    [Fact]
    public async Task GetEligibleCandidates_Strict_SedanCategory_Returns4Candidates()
    {
        // 3 Sedan candidates + 1 empty-groups candidate = 4 eligible
        await using var ctx = _fixture.CreateDbContext();
        var results = await ctx.GetEligibleCandidatesAsync(
            _sedanCategoryId,
            _electionId,
            GroupPolicy.Strict);

        results.Should().HaveCount(4,
            because: "3 candidates with Groups=['Sedan'] plus 1 with Groups=[] " +
                     "are all eligible for a Sedan-restricted category");

        results.Should().NotContain(c => c.Groups.Contains("SUV"),
            because: "SUV candidates must be filtered out in strict mode");
    }

    [Fact]
    public async Task GetEligibleCandidates_Strict_SUVCategory_Returns3Candidates()
    {
        // 2 SUV candidates + 1 empty-groups candidate = 3 eligible
        await using var ctx = _fixture.CreateDbContext();
        var results = await ctx.GetEligibleCandidatesAsync(
            _suvCategoryId,
            _electionId,
            GroupPolicy.Strict);

        results.Should().HaveCount(3,
            because: "2 candidates with Groups=['SUV'] plus 1 with Groups=[] " +
                     "are all eligible for a SUV-restricted category");

        results.Should().NotContain(c => c.Groups.Contains("Sedan"),
            because: "Sedan candidates must be filtered out in strict mode");
    }

    [Fact]
    public async Task GetEligibleCandidates_Strict_NullRequiredGroup_ReturnsAll()
    {
        // required_group = null → every candidate is eligible
        await using var ctx = _fixture.CreateDbContext();
        var results = await ctx.GetEligibleCandidatesAsync(
            _unrestrictedCategoryId,
            _electionId,
            GroupPolicy.Strict);

        results.Should().HaveCount(6,
            because: "when required_group is null, candidate_eligible_for_category " +
                     "returns true for all 6 candidates");
    }

    // ------------------------------------------------------------------
    // Permissive mode — all candidates for the election returned
    // ------------------------------------------------------------------

    [Fact]
    public async Task GetEligibleCandidates_Permissive_ReturnsAllCandidatesIgnoringRequiredGroup()
    {
        // Permissive ignores group eligibility — all 6 candidates come back
        await using var ctx = _fixture.CreateDbContext();
        var results = await ctx.GetEligibleCandidatesAsync(
            _sedanCategoryId,   // category doesn't matter in permissive mode
            _electionId,
            GroupPolicy.Permissive);

        results.Should().HaveCount(6,
            because: "permissive mode returns all candidates for the election " +
                     "regardless of category.required_group");
    }
}
