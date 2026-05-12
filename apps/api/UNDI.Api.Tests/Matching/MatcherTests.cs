using FluentAssertions;
using Microsoft.Extensions.Options;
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

    // -------------------------------------------------------------------------
    // Cycle 3.3 — Fuzzy match: close spelling
    // -------------------------------------------------------------------------

    [Fact]
    public void FuzzyMatch_CloseSpelling_ReturnsFuzzyAtConfidenceAboveThreshold()
    {
        // Plan-001 line 611-616 verbatim. "Sesaidi" is a close but not exact
        // misspelling of "Saiyidi" — exact-miss must escalate to FuzzySharp,
        // which should score the pair high enough (TokenSetRatio ≥ 85) to
        // return a Fuzzy hit at >= 0.75 confidence.
        var saiyidi = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Saiyidi",
            Aliases = [],
            Groups = [],
        };
        var roster = new[] { saiyidi };

        var result = new Matcher().Match("Sesaidi", roster);

        result.Type.Should().Be(MatchType.Fuzzy);
        result.Confidence.Should().BeGreaterThanOrEqualTo(0.75m);
        result.CandidateId.Should().Be(saiyidi.Id);
        // MatchedName must echo canonical FullName (architect verdict §7).
        result.MatchedName.Should().Be("Saiyidi");
    }

    // -------------------------------------------------------------------------
    // Cycle 3.3 — Fuzzy match: totally different input → NoMatch
    // -------------------------------------------------------------------------

    [Fact]
    public void FuzzyMatch_TotallyDifferent_ReturnsNoMatch()
    {
        // Plan-001 line 617-619 verbatim. A junk input must not produce a
        // fuzzy hit — TokenSetRatio against "Alice Smith" stays well below
        // the 85-threshold, so the matcher falls back to NoMatch.
        var alice = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Alice Smith",
            Aliases = [],
            Groups = [],
        };

        var result = new Matcher().Match("Xyz123Qwerty", new[] { alice });

        result.Type.Should().Be(MatchType.NoMatch);
        result.Confidence.Should().Be(0.0m);
    }

    // -------------------------------------------------------------------------
    // Cycle 3.3 REFACTOR — FuzzyThreshold override drops borderline hit to NoMatch
    // -------------------------------------------------------------------------

    [Fact]
    public void FuzzyMatch_FuzzyThresholdRaised_DropsBorderlineHitToNoMatch()
    {
        // Pins plan-001 line 625: MatchingOptions.FuzzyThreshold must be honoured.
        // The canonical "Sesaidi" vs "Saiyidi" pair scores TokenSetRatio=71 and
        // Levenshtein=3 — at default options it publishes as Fuzzy, but tightening
        // FuzzyThreshold to 0.95 (and keeping LevenshteinMax=2) drops both gates,
        // so the operator-level threshold must take effect.
        var saiyidi = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Saiyidi",
            Aliases = [],
            Groups = [],
        };
        var roster = new[] { saiyidi };

        var strictOptions = Options.Create(new MatchingOptions
        {
            FuzzyThreshold = 0.95m,
            LevenshteinMax = 2,
        });
        var strictMatcher = new Matcher(strictOptions);

        var result = strictMatcher.Match("Sesaidi", roster);

        result.Type.Should().Be(MatchType.NoMatch);
        result.Confidence.Should().Be(0.0m);
        result.CandidateId.Should().BeNull();

        // Sanity: the same pair at default options is still a Fuzzy hit, so the
        // override is genuinely doing the gating (not a regression in the matcher).
        var defaultResult = new Matcher().Match("Sesaidi", roster);
        defaultResult.Type.Should().Be(MatchType.Fuzzy);
    }
}
