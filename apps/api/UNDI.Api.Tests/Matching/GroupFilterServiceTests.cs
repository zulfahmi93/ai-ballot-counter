using FluentAssertions;
using UNDI.Api.Matching;
using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Tests.Matching;

/// <summary>
/// Unit tests for <see cref="GroupFilterService"/> (Cycle 3.6).
/// In-memory mirror of the SQL helper <c>candidate_eligible_for_category</c>
/// defined in <c>supabase/migrations/001_init.sql</c>. Rule (locked Cycle 1.2):
///   strict: candidate eligible if
///     category.RequiredGroup is null
///     OR candidate.Groups is empty
///     OR category.RequiredGroup ∈ candidate.Groups
///   permissive: all candidates returned, no filtering
/// </summary>
public sealed class GroupFilterServiceTests
{
    private static readonly Category SedanCategory = new()
    {
        Id = Guid.NewGuid(),
        Title = "Best Sedan",
        RequiredGroup = "Sedan",
        DisplayOrder = 1,
        Required = true,
    };

    private static readonly Category NullGroupCategory = new()
    {
        Id = Guid.NewGuid(),
        Title = "Open Category",
        RequiredGroup = null,
        DisplayOrder = 2,
        Required = true,
    };

    // 5 candidates: 3 Sedan, 2 SUV
    private static readonly IReadOnlyList<Candidate> AllCandidates =
    [
        new() { Id = Guid.NewGuid(), FullName = "S1", Groups = ["Sedan"], Aliases = [] },
        new() { Id = Guid.NewGuid(), FullName = "S2", Groups = ["Sedan"], Aliases = [] },
        new() { Id = Guid.NewGuid(), FullName = "S3", Groups = ["Sedan"], Aliases = [] },
        new() { Id = Guid.NewGuid(), FullName = "U1", Groups = ["SUV"],   Aliases = [] },
        new() { Id = Guid.NewGuid(), FullName = "U2", Groups = ["SUV"],   Aliases = [] },
    ];

    [Fact]
    public void FilterCandidates_Strict_ByRequiredGroup()
    {
        var eligible = GroupFilterService.GetEligibleCandidates(
            SedanCategory, AllCandidates, GroupPolicy.Strict);

        eligible.Should().HaveCount(3);
        eligible.Should().OnlyContain(c => c.Groups.Contains("Sedan"));
    }

    [Fact]
    public void FilterCandidates_Strict_NullRequiredGroup_ReturnsAll()
    {
        var eligible = GroupFilterService.GetEligibleCandidates(
            NullGroupCategory, AllCandidates, GroupPolicy.Strict);

        eligible.Should().HaveCount(5);
    }

    [Fact]
    public void FilterCandidates_Strict_EmptyGroupsCandidate_AlwaysEligible()
    {
        var universal = new Candidate
        {
            Id = Guid.NewGuid(),
            FullName = "Universal",
            Groups = [],
            Aliases = [],
        };

        var eligible = GroupFilterService.GetEligibleCandidates(
            SedanCategory, [universal], GroupPolicy.Strict);

        eligible.Should().Contain(universal);
    }

    [Fact]
    public void FilterCandidates_Permissive_ReturnsAllIgnoringRequiredGroup()
    {
        var eligible = GroupFilterService.GetEligibleCandidates(
            SedanCategory, AllCandidates, GroupPolicy.Permissive);

        eligible.Should().HaveCount(5);
    }
}
