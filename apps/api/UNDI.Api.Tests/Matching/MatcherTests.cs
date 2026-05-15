using FluentAssertions;
using Microsoft.Extensions.Options;
using Phonix;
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

    // -------------------------------------------------------------------------
    // Cycle 3.4 — Phonetic match: Malay variants via Double Metaphone
    // -------------------------------------------------------------------------

    /// <summary>
    /// Plan-001 line 634-638 verbatim, adapted with phonetic-only theory data.
    /// The sketch pairs (Fauzy/Fauzi, Aishah/Aisyah, Saadiah/Sadiah) are
    /// Levenshtein-1 noise — they fuzzy-hit at default options and would pass
    /// this test for the wrong reason (returning MatchType.Fuzzy not Phonetic).
    /// The orchestrator pre-checked replacements that are pure phonetic-only:
    /// at default options (FuzzyThreshold=0.70, LevenshteinMax=2) each pair
    /// fails BOTH fuzzy gates (Lev≥3, TokenSetRatio≤67) yet shares an identical
    /// Double Metaphone primary code, so the only path to a hit is the new
    /// phonetic tier.
    ///
    ///   • "Mohamed" vs "Muhammad" → DM=MHMT, Lev=3, Token=67
    ///   • "Faiq"    vs "Fayyaq"   → DM=FK,   Lev=3, Token=60
    ///   • "Phaizal" vs "Faisal"   → DM=FSL,  Lev=3, Token=62
    /// </summary>
    [Theory]
    [InlineData("Mohamed", "Muhammad")]
    [InlineData("Faiq",    "Fayyaq")]
    [InlineData("Phaizal", "Faisal")]
    public void PhoneticMatch_MalayVariants_ReturnsPhoneticType(string written, string rosterName)
    {
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = rosterName,
            Aliases = [],
            Groups = [],
        };

        var result = new Matcher().Match(written, new[] { candidate });

        result.Type.Should().Be(MatchType.Phonetic);
        result.Confidence.Should().Be(0.75m);
        result.CandidateId.Should().Be(candidate.Id);
        // MatchedName echoes canonical FullName (architect verdict §7).
        result.MatchedName.Should().Be(rosterName);
    }

    // -------------------------------------------------------------------------
    // Cycle 3.4 REFACTOR — PhoneticFuzzy when both tiers fire on same candidate
    // -------------------------------------------------------------------------

    /// <summary>
    /// Plan-001 line 644 + orchestrator rule: when fuzzy AND phonetic both fire
    /// for the SAME candidate, the result is MatchType.PhoneticFuzzy at
    /// max(fuzzyConfidence, 0.75).
    ///
    ///   "Khaled" vs "Khalid":
    ///     • Double Metaphone primary code: KLT = KLT  → phonetic match
    ///     • FuzzySharp TokenSetRatio: 83, Levenshtein: 1 → fuzzy gates pass
    ///       (raw confidence 0.83 ≥ default FuzzyThreshold 0.70 AND Lev ≤ 2)
    ///     • Implementer rule: phonetic on same candidate upgrades Fuzzy →
    ///       PhoneticFuzzy at max(0.83, 0.75) = 0.83
    /// </summary>
    [Fact]
    public void PhoneticFuzzy_BothTiersHitSameCandidate_ReturnsPhoneticFuzzyAtMaxConfidence()
    {
        var khalid = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Khalid",
            Aliases = [],
            Groups = [],
        };

        var result = new Matcher().Match("Khaled", new[] { khalid });

        result.Type.Should().Be(MatchType.PhoneticFuzzy);
        // FuzzySharp.TokenSetRatio("khaled","khalid")=83 — drives confidence
        // above the 0.75 phonetic floor, so the max is the fuzzy ratio.
        // The exact 0.83m pin is FuzzySharp-version-locked at 2.0.2 (see
        // apps/api/UNDI.Api/UNDI.Api.csproj). If the package is upgraded and
        // the score drifts, update this pin together with the version bump.
        result.Confidence.Should().Be(0.83m);
        result.CandidateId.Should().Be(khalid.Id);
        result.MatchedName.Should().Be("Khalid");
    }

    // -------------------------------------------------------------------------
    // Cycle 3.4 REFACTOR — Empty primary code must not phonetic-hit
    // -------------------------------------------------------------------------

    /// <summary>
    /// Reviewer-pinned edge case: Phonix Double Metaphone encodes purely
    /// non-alphabetic input (e.g. "12345") to an empty primary code. Without
    /// the guard, the input's empty code would collide with every candidate
    /// whose name also encodes to "" — a silent false-positive. The
    /// <c>SafePrimary</c> helper plus the <c>!string.IsNullOrEmpty(...)</c>
    /// guards in <c>Matcher</c> must drop both sides to NoMatch.
    ///
    /// (Fuzzy tier is also a miss on this pair: "12345" vs "55555" scores
    /// TokenSetRatio=0 and Levenshtein=4 — well outside the default gates.)
    /// </summary>
    [Fact]
    public void PhoneticMatch_EmptyPrimaryCode_DoesNotPhoneticHit()
    {
        var digitsCandidate = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "55555",
            Aliases = [],
            Groups = [],
        };

        var result = new Matcher().Match("12345", new[] { digitsCandidate });

        result.Type.Should().Be(MatchType.NoMatch);
        result.Confidence.Should().Be(0.0m);
        result.CandidateId.Should().BeNull();
    }

    // -------------------------------------------------------------------------
    // Cycle 3.4 retroactive REVIEW NIT — pin Phonix BuildKey codes used by
    // the Theory above so documentation drift is caught explicitly. Without
    // this, a Phonix update that re-encodes any of these strings could let
    // the Theory continue to pass (because both sides still encode identically)
    // while the comment block above (claiming MHMT / FK / FSL / KLT) silently
    // becomes a lie. Pinning the exact code surfaces drift via test failure.
    // -------------------------------------------------------------------------

    [Fact]
    public void PhoneticEncoder_MalayVariants_ProducePinnedPrimaryCodes()
    {
        // Pinned against Phonix 1.0.2 (see apps/api/UNDI.Api/UNDI.Api.csproj).
        // If the package is upgraded and any code shifts, update both this
        // test AND the comment blocks of the Phonetic / PhoneticFuzzy theory
        // rows above in the same commit.
        var dm = new DoubleMetaphone();

        dm.BuildKey("mohamed").Should().Be("MHMT");
        dm.BuildKey("muhammad").Should().Be("MHMT");
        dm.BuildKey("faiq").Should().Be("FK");
        dm.BuildKey("fayyaq").Should().Be("FK");
        dm.BuildKey("phaizal").Should().Be("FSL");
        dm.BuildKey("faisal").Should().Be("FSL");
        dm.BuildKey("khaled").Should().Be("KLT");
        dm.BuildKey("khalid").Should().Be("KLT");
    }

    // -------------------------------------------------------------------------
    // Cycle 3.5 — Multi-match ambiguity
    // -------------------------------------------------------------------------

    /// <summary>
    /// Plan-001 line 654-660 verbatim, adapted with a pair whose scores actually
    /// fall within the &lt; 0.05 ambiguous-gate window.
    ///
    /// Pre-RED probe (recorded in apps/docs/cycles/3.5.md):
    ///   input "shuhada"
    ///     • "shahuda" → TokenSetRatio=71, Levenshtein=2, DM='XHT' (matches input
    ///                   primary 'XHT') → fuzzy ratio floored to 0.75, phonetic
    ///                   floor 0.75 → score = max(0.75, 0.75) = 0.75
    ///     • "sahuda"  → TokenSetRatio=77, Levenshtein=3, DM='SHT' (no phonetic
    ///                   match) → score = 0.77 (fuzzy ratio path, above floor)
    ///   gap = 0.02 &lt; 0.05; both ≥ FuzzyThreshold (0.70) → Ambiguous.
    ///
    /// Plan-001 line 656 sketches "Shuhadah" + "Shahuda" — that pair scores 0.93
    /// vs 0.75 (gap 0.18) at the matcher's default options and is NOT ambiguous,
    /// so the orchestrator's pre-RED probe step ("swap test candidates to a closer
    /// pair") was applied. The input "Shuhada" is preserved from the plan sketch.
    /// </summary>
    [Fact]
    public void Match_TwoCloseOptions_Ambiguous()
    {
        var shahuda = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Shahuda",
            Aliases = [],
            Groups = [],
        };
        var sahuda = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Sahuda",
            Aliases = [],
            Groups = [],
        };
        var roster = new[] { shahuda, sahuda };

        var result = new Matcher().Match("Shuhada", roster);

        result.Type.Should().Be(MatchType.Ambiguous);
        result.TopCandidates.Should().HaveCount(2);
        // Both candidates appear; ordering is by score descending so Sahuda (0.77)
        // is first, Shahuda (0.75) second. The plan-001 assertion only requires
        // the gap to be < 0.05, not a specific ordering.
        (result.TopCandidates[0].Confidence - result.TopCandidates[1].Confidence)
            .Should().BeLessThan(0.05m);
        result.TopCandidates[0].Confidence.Should().BeGreaterThanOrEqualTo(result.TopCandidates[1].Confidence);
        // Confidence on the result echoes the top-1 score (per the locked
        // post-3.1 contract: same field used for single-candidate results).
        result.Confidence.Should().Be(result.TopCandidates[0].Confidence);
    }

    /// <summary>
    /// Plan-001 line 661-662 verbatim. When input matches one candidate exactly,
    /// Ambiguous must never override Exact — even if another roster candidate
    /// would otherwise have been a close-but-different score.
    /// </summary>
    [Fact]
    public void Match_ClearWinner_NotAmbiguous()
    {
        var alice = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Alice Smith",
            Aliases = [],
            Groups = [],
        };
        var shuhadah = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Shuhadah",
            Aliases = [],
            Groups = [],
        };
        var roster = new[] { alice, shuhadah };

        var result = new Matcher().Match("Alice Smith", roster);

        result.Type.Should().NotBe(MatchType.Ambiguous);
        // Input is identical to roster[0].FullName → must publish Exact at 1.0.
        result.Type.Should().Be(MatchType.Exact);
        result.Confidence.Should().Be(1.0m);
        result.CandidateId.Should().Be(alice.Id);
        // Architect §1: TopCandidates stays empty on non-Ambiguous results.
        result.TopCandidates.Should().BeEmpty();
    }

    /// <summary>
    /// Plan-001 line 667 reviewer checklist: "top-3 cap; ties at position 3 handled".
    /// Pre-RED probe (recorded in apps/docs/cycles/3.5.md):
    ///   input "nora" → 4-candidate roster:
    ///     • "Norah" → 0.89 (fuzzy ratio 89, phonetic SR=SR)
    ///     • "Noria" → 0.89 (fuzzy ratio 89, phonetic NR≠SR mismatch but fuzzy wins)
    ///     • "Nur"   → 0.75 (phonetic floor — NR=NR ... actually SR for input)
    ///     • "Nure"  → 0.75 (phonetic floor — same as Nur)
    ///   Top-1 vs top-2 gap = 0.00 → Ambiguous active.
    ///   Top-3 cap → only 3 candidates in TopCandidates; position 3 is Nur OR Nure,
    ///   not both. Tiebreak must be deterministic (no flakiness across runs).
    /// </summary>
    [Fact]
    public void Match_FourCandidatesWithTieAtPositionThree_CapsAtThreeDeterministically()
    {
        // Note: we use FIXED Ids in source-iteration order so that any deterministic
        // tiebreak (whether by CandidateId-ascending or by source-iteration order)
        // is itself stable across the two Match runs we perform.
        var norah  = new Candidate { Id = new Guid("11111111-1111-1111-1111-111111111111"), ElectionId = Guid.NewGuid(), FullName = "Norah", Aliases = [], Groups = [] };
        var noria  = new Candidate { Id = new Guid("22222222-2222-2222-2222-222222222222"), ElectionId = Guid.NewGuid(), FullName = "Noria", Aliases = [], Groups = [] };
        var nur    = new Candidate { Id = new Guid("33333333-3333-3333-3333-333333333333"), ElectionId = Guid.NewGuid(), FullName = "Nur",   Aliases = [], Groups = [] };
        var nure   = new Candidate { Id = new Guid("44444444-4444-4444-4444-444444444444"), ElectionId = Guid.NewGuid(), FullName = "Nure",  Aliases = [], Groups = [] };
        var roster = new[] { norah, noria, nur, nure };

        var matcher = new Matcher();
        var first  = matcher.Match("Nora", roster);
        var second = matcher.Match("Nora", roster);

        first.Type.Should().Be(MatchType.Ambiguous);
        first.TopCandidates.Should().HaveCount(3, "top-3 cap honoured even with 4-candidate roster");
        // Determinism: two invocations against the same roster must agree on
        // which of the tied position-3 candidates is selected.
        first.TopCandidates.Select(t => t.CandidateId)
             .Should().Equal(second.TopCandidates.Select(t => t.CandidateId));
        // Position 3 is one of Nur/Nure (the tied pair), not both.
        var positionThreeId = first.TopCandidates[2].CandidateId;
        new[] { nur.Id, nure.Id }.Should().Contain(positionThreeId);
        // Top-2 are the two 0.89 scorers (Norah, Noria — in either order).
        var topTwoIds = first.TopCandidates.Take(2).Select(t => t.CandidateId).ToHashSet();
        topTwoIds.Should().BeEquivalentTo(new[] { norah.Id, noria.Id });
    }

    // -------------------------------------------------------------------------
    // Cycle 3.7 — Split-floor pinning (PhoneticConfidenceFloor knob)
    // -------------------------------------------------------------------------

    /// <summary>
    /// Cycle 3.7 pinning: raising FuzzyThreshold to 0.95 must NOT drop pure-phonetic
    /// hits to NoMatch, because PhoneticConfidenceFloor (0.75 default) is a separate
    /// knob that gates the phonetic-only tier. This is the operator-warning case
    /// flagged in MatchingOptions.FuzzyThreshold's XML doc and tracked as the
    /// 3.4/3.5 follow-up row in plan-001 §"Cycle follow-ups".
    ///
    /// Pair: "Mohamed" vs "Muhammad" — DM primary MHMT=MHMT (phonetic-only;
    /// ratio 67, Lev 3 — both fuzzy gates miss).
    /// </summary>
    [Fact]
    public void PhoneticOnly_RaisedFuzzyThreshold_StillPublishesAtPhoneticFloor()
    {
        var muhammad = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Muhammad",
            Aliases = [],
            Groups = [],
        };
        var options = Options.Create(new MatchingOptions
        {
            FuzzyThreshold = 0.95m,
            LevenshteinMax = 2,
            PhoneticConfidenceFloor = 0.75m,
        });

        var result = new Matcher(options).Match("Mohamed", new[] { muhammad });

        result.Type.Should().Be(MatchType.Phonetic);
        result.Confidence.Should().Be(0.75m);
        result.CandidateId.Should().Be(muhammad.Id);
    }

    // -------------------------------------------------------------------------
    // Cycle 3.7 — PhoneticFuzzyMinConfidence pinning
    // -------------------------------------------------------------------------

    /// <summary>
    /// Cycle 3.7 pinning: PhoneticFuzzyMinConfidence is a separate gate on the
    /// PhoneticFuzzy upgrade band. Default-binds to FuzzyThreshold, so preserves
    /// 3.4's Khaled/Khalid behaviour. Raising it above the fuzzy ratio demotes
    /// PhoneticFuzzy back to either Fuzzy (if fuzzy gate still met) or Phonetic
    /// (per-tier downgrade depends on which tier qualifies independently).
    ///
    /// Pair: "Khaled" vs "Khalid" — ratio 83, Lev 1, DM KLT=KLT. At default
    /// MinConfidence (0.70) → PhoneticFuzzy at 0.83. At MinConfidence = 0.90
    /// (above the fuzzy ratio) → drops back to Fuzzy at 0.83 because the fuzzy
    /// gate alone still qualifies and phonetic identity no longer composes.
    /// </summary>
    [Fact]
    public void PhoneticFuzzyMinConfidence_RaisedAboveFuzzyRatio_DowngradesToFuzzy()
    {
        var khalid = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Khalid",
            Aliases = [],
            Groups = [],
        };
        var options = Options.Create(new MatchingOptions
        {
            PhoneticFuzzyMinConfidence = 0.90m, // above the 0.83 fuzzy ratio
        });

        var result = new Matcher(options).Match("Khaled", new[] { khalid });

        result.Type.Should().Be(MatchType.Fuzzy);
        result.Confidence.Should().Be(0.83m);
        result.CandidateId.Should().Be(khalid.Id);
    }

    // -------------------------------------------------------------------------
    // Cycle 3.9 — RosterIndex precompute spy
    // -------------------------------------------------------------------------

    /// <summary>
    /// Cycle 3.9 pinning: RosterIndex.Build() must precompute normalized names and
    /// phonetic codes for all candidates so that Match() does NOT re-normalize on
    /// every candidate scan (Fuzzy fallback must be efficient).
    ///
    /// Verify that IndexedCandidate entries are materialized with:
    ///   - NormalizedFullName (Normalizer.Prepare(FullName))
    ///   - NormalizedAliases (Normalizer.Prepare(alias) for each)
    ///   - FullNamePrimary and AliasPrimaries (Double Metaphone primary codes)
    ///
    /// Test: 2 candidates (Alice + 1 alias, Bob + 1 alias) → 2 IndexedCandidate entries
    /// with all precomputed fields populated and matching expected values.
    /// </summary>
    [Fact]
    public void RosterIndex_Build_PrecomputesNormalizedNamesAndDmCodes()
    {
        // Arrange
        var alice = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Alice Smith",
            Aliases = ["Ali"],
            Groups = [],
        };
        var bob = new Candidate
        {
            Id = Guid.NewGuid(),
            ElectionId = Guid.NewGuid(),
            FullName = "Bob Johnson",
            Aliases = ["bobby"],
            Groups = [],
        };

        // Act
        var index = RosterIndex.Build(new[] { alice, bob });

        // Assert
        var indexed = index.IndexedCandidates;
        indexed.Should().HaveCount(2);

        // Alice entry (position 0, source order)
        indexed[0].Source.Should().Be(alice);
        indexed[0].NormalizedFullName.Should().Be(Normalizer.Prepare("Alice Smith"));
        indexed[0].NormalizedAliases.Should().ContainSingle().Which
            .Should().Be(Normalizer.Prepare("Ali"));
        indexed[0].FullNamePrimary.Should().NotBeNullOrEmpty();
        indexed[0].AliasPrimaries.Should().ContainSingle().Which.Should().NotBeNullOrEmpty();

        // Bob entry (position 1, source order)
        indexed[1].Source.Should().Be(bob);
        indexed[1].NormalizedFullName.Should().Be(Normalizer.Prepare("Bob Johnson"));
        indexed[1].NormalizedAliases.Should().ContainSingle().Which
            .Should().Be(Normalizer.Prepare("bobby"));
        indexed[1].FullNamePrimary.Should().NotBeNullOrEmpty();
        indexed[1].AliasPrimaries.Should().ContainSingle().Which.Should().NotBeNullOrEmpty();
    }
}
