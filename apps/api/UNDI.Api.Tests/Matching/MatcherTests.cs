using FluentAssertions;
using UNDI.Api.Matching;
using UNDI.Api.Persistence.Entities;
// Disambiguate from System.IO.MatchType which is pulled in by ImplicitUsings.
using MatchType = UNDI.Api.Matching.MatchType;

namespace UNDI.Api.Tests.Matching;

/// <summary>
/// Unit tests for <see cref="Matcher"/> exact-match behaviour (Cycle 3.1).
/// All tests are pure in-memory — no database or Testcontainers required.
/// Each test builds its own minimal roster inline.
/// </summary>
public sealed class MatcherTests
{
    // -------------------------------------------------------------------------
    // Full-name exact match
    // -------------------------------------------------------------------------

    [Fact]
    public void Match_ByFullName_Exact_ReturnsConfidenceOne()
    {
        // Arrange
        var alice = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Alice Smith",
            Aliases = [],
            Groups = [],
        };

        var roster = new[] { alice };
        var sut = new Matcher();

        // Act
        var result = sut.Match("Alice Smith", roster);

        // Assert
        result.Confidence.Should().Be(1.0m);
        result.Type.Should().Be(MatchType.Exact);
        result.CandidateId.Should().Be(alice.Id);
        result.MatchedName.Should().Be("Alice Smith");
        result.TopCandidates.Should().BeEmpty();
    }

    // -------------------------------------------------------------------------
    // Alias exact match
    // -------------------------------------------------------------------------

    [Fact]
    public void Match_ByAlias_Exact_ReturnsConfidenceOne()
    {
        // Arrange
        var alice = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Alice Smith",
            Aliases = ["alice"],
            Groups = [],
        };

        var roster = new[] { alice };
        var sut = new Matcher();

        // Act
        var result = sut.Match("alice", roster);

        // Assert
        result.Confidence.Should().Be(1.0m);
        result.Type.Should().Be(MatchType.Exact);
        result.CandidateId.Should().Be(alice.Id);
        // MatchedName must be the canonical FullName, NOT the alias the input
        // resolved through. Locked by architect verdict §7.
        result.MatchedName.Should().Be("Alice Smith");
        result.TopCandidates.Should().BeEmpty();
    }

    // -------------------------------------------------------------------------
    // Case-insensitive exact match
    // -------------------------------------------------------------------------

    [Fact]
    public void Match_CaseInsensitive_ReturnsConfidenceOne()
    {
        // Arrange
        var alice = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Alice Smith",
            Aliases = [],
            Groups = [],
        };

        var roster = new[] { alice };
        var sut = new Matcher();

        // Act
        var result = sut.Match("ALICE SMITH", roster);

        // Assert
        result.Confidence.Should().Be(1.0m);
        result.Type.Should().Be(MatchType.Exact);
        result.CandidateId.Should().Be(alice.Id);
        // Input is upper-cased; MatchedName must still echo the canonical
        // stored FullName "Alice Smith", not the input. Locked by architect §7.
        result.MatchedName.Should().Be("Alice Smith");
        result.TopCandidates.Should().BeEmpty();
    }

    // -------------------------------------------------------------------------
    // Empty roster → NoMatch
    // -------------------------------------------------------------------------

    [Fact]
    public void Match_EmptyRoster_NoMatch()
    {
        // Arrange
        var sut = new Matcher();

        // Act
        var result = sut.Match("anyone", Array.Empty<Candidate>());

        // Assert
        result.Type.Should().Be(MatchType.NoMatch);
        result.Confidence.Should().Be(0.0m);
        result.CandidateId.Should().BeNull();
        result.TopCandidates.Should().BeEmpty();
    }

    // -------------------------------------------------------------------------
    // Precompute pinning — per-call and precomputed paths must agree
    // -------------------------------------------------------------------------

    [Fact]
    public void Match_PerCallAndPrecomputed_ReturnEquivalentResults()
    {
        // Pins plan-001 line 582: building the index once and reusing it must
        // produce the same MatchResult as the convenience per-call overload.
        // A future implementer must NOT inline a divergent fast-path for the
        // per-call entry — both routes go through the same matching logic.
        var alice = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Alice Smith",
            Aliases = ["alice"],
            Groups = [],
        };
        var bob = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Bob Lee",
            Aliases = [],
            Groups = [],
        };
        var roster = new[] { alice, bob };

        var matcher = new Matcher();

        // Per-call path
        var perCall = matcher.Match("alice", roster);

        // Precomputed path
        var index = RosterIndex.Build(roster);
        var precomputed = matcher.Match("alice", index);

        // Records have value equality — BeEquivalentTo covers the whole graph,
        // but pin the load-bearing fields explicitly for failure clarity.
        precomputed.Should().BeEquivalentTo(perCall);
        precomputed.CandidateId.Should().Be(alice.Id);
        precomputed.MatchedName.Should().Be("Alice Smith");
        precomputed.Confidence.Should().Be(1.0m);
        precomputed.Type.Should().Be(MatchType.Exact);
    }
}
