using UNDI.Api.Persistence;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Tests.Endpoints.Helpers;

/// <summary>
/// Convenience methods for seeding test data into the database.
/// All methods return the created entity's ID for use in assertions.
/// </summary>
public static class SeedHelper
{
    /// <summary>
    /// Seeds an organisation, template, election, categories, candidates, and ballot.
    /// Returns all IDs needed for endpoint tests.
    /// </summary>
    public static async Task<ElectionSeed> SeedElectionWithBallot(
        ApplicationDbContext ctx,
        int categoryCount = 3,
        int candidateCount = 3)
    {
        // Org + Template
        var org = new Organisation { Name = "Test Org" };
        ctx.Organisations.Add(org);

        var template = new BallotTemplate
        {
            Organisation = org,
            Name = "Test Template",
        };
        ctx.BallotTemplates.Add(template);

        // Election
        var election = new Election
        {
            Organisation = org,
            Template = template,
            Name = "Test Election",
            Status = ElectionStatus.Draft,
            GroupPolicy = GroupPolicy.Permissive,
        };
        ctx.Elections.Add(election);
        await ctx.SaveChangesAsync();

        // Categories
        var categories = new List<Category>();
        for (int i = 1; i <= categoryCount; i++)
        {
            var cat = new Category
            {
                Template = template,
                Title = $"Category {i}",
                RequiredGroup = null,
                DisplayOrder = i,
                Required = true,
            };
            ctx.Categories.Add(cat);
            categories.Add(cat);
        }
        await ctx.SaveChangesAsync();

        // Candidates
        var candidates = new List<Candidate>();
        for (int i = 1; i <= candidateCount; i++)
        {
            var cand = new Candidate
            {
                ElectionId = election.Id,
                FullName = $"Candidate {i}",
                Aliases = [$"cand{i}"],
                Groups = [],
            };
            ctx.Candidates.Add(cand);
            candidates.Add(cand);
        }
        await ctx.SaveChangesAsync();

        // Ballot
        var ballot = new Ballot
        {
            ElectionId = election.Id,
            ImageUrl = "https://example.com/ballot.jpg",
            Status = BallotStatus.Queued,
        };
        ctx.Ballots.Add(ballot);
        await ctx.SaveChangesAsync();

        return new ElectionSeed(
            OrganisationId: org.Id,
            TemplateId: template.Id,
            ElectionId: election.Id,
            CategoryIds: categories.Select(c => c.Id).ToList(),
            CandidateIds: candidates.Select(c => c.Id).ToList(),
            BallotId: ballot.Id);
    }

    /// <summary>
    /// Seeds just an election with categories and candidates.
    /// Returns IDs without creating a ballot.
    /// </summary>
    public static async Task<ElectionSeed> SeedElection(
        ApplicationDbContext ctx,
        int categoryCount = 3,
        int candidateCount = 3)
    {
        // Org + Template
        var org = new Organisation { Name = "Test Org" };
        ctx.Organisations.Add(org);

        var template = new BallotTemplate
        {
            Organisation = org,
            Name = "Test Template",
        };
        ctx.BallotTemplates.Add(template);

        // Election
        var election = new Election
        {
            Organisation = org,
            Template = template,
            Name = "Test Election",
            Status = ElectionStatus.Draft,
            GroupPolicy = GroupPolicy.Permissive,
        };
        ctx.Elections.Add(election);
        await ctx.SaveChangesAsync();

        // Categories
        var categories = new List<Category>();
        for (int i = 1; i <= categoryCount; i++)
        {
            var cat = new Category
            {
                Template = template,
                Title = $"Category {i}",
                RequiredGroup = null,
                DisplayOrder = i,
                Required = true,
            };
            ctx.Categories.Add(cat);
            categories.Add(cat);
        }
        await ctx.SaveChangesAsync();

        // Candidates
        var candidates = new List<Candidate>();
        for (int i = 1; i <= candidateCount; i++)
        {
            var cand = new Candidate
            {
                ElectionId = election.Id,
                FullName = $"Candidate {i}",
                Aliases = [$"cand{i}"],
                Groups = [],
            };
            ctx.Candidates.Add(cand);
            candidates.Add(cand);
        }
        await ctx.SaveChangesAsync();

        return new ElectionSeed(
            OrganisationId: org.Id,
            TemplateId: template.Id,
            ElectionId: election.Id,
            CategoryIds: categories.Select(c => c.Id).ToList(),
            CandidateIds: candidates.Select(c => c.Id).ToList(),
            BallotId: Guid.Empty);
    }
}

/// <summary>
/// Result of seeding an election with all related entities.
/// </summary>
public record ElectionSeed(
    Guid OrganisationId,
    Guid TemplateId,
    Guid ElectionId,
    List<Guid> CategoryIds,
    List<Guid> CandidateIds,
    Guid BallotId);
