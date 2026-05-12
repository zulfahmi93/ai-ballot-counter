using FuzzySharp;
using Microsoft.Extensions.Options;
using Phonix;
using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Matching;

/// <summary>
/// Production implementation of <see cref="IMatcher"/>.
/// Registered as <c>AddSingleton&lt;IMatcher, Matcher&gt;()</c> in Program.cs;
/// <c>IOptions&lt;MatchingOptions&gt;</c> is itself singleton in the DI default
/// container, so singleton-scoped resolution is safe.
/// Cycle 3.1: exact lookup against the normalized roster index.
/// Cycle 3.3: fuzzy fallback via FuzzySharp <c>TokenSetRatio</c> + <c>Levenshtein</c>,
/// gated by <see cref="MatchingOptions.FuzzyThreshold"/> and
/// <see cref="MatchingOptions.LevenshteinMax"/>.
/// Cycle 3.4: phonetic fallback via Phonix Double Metaphone primary-code comparison.
/// When the fuzzy tier finds a hit AND the same candidate ALSO matches phonetically,
/// the result is upgraded to <see cref="MatchType.PhoneticFuzzy"/> at
/// <c>max(fuzzyConfidence, 0.75)</c>. Pure phonetic (fuzzy missed, phonetic hit
/// any candidate) publishes <see cref="MatchType.Phonetic"/> at flat 0.75.
/// Cycle 3.5: when the top-2 candidates score within
/// <see cref="AmbiguousGap"/> of each other (and both clear the fuzzy gate),
/// publish <see cref="MatchType.Ambiguous"/> with the top-3 candidates in
/// <see cref="MatchResult.TopCandidates"/>. Exact never escalates to Ambiguous.
/// </summary>
internal sealed class Matcher : IMatcher
{
    // Lower bound on published Fuzzy confidence (architect §5 — Confidence ∈ [0,1];
    // we reserve [PublishConfidenceFloor, 1.0) for Fuzzy and 1.0 for Exact).
    // 0.75m matches plan-001 line 615's locked RED test floor.
    private const decimal PublishConfidenceFloor = 0.75m;

    // Cycle 3.4: flat phonetic confidence per plan-001 line 640
    // ("compare first code; confidence = 0.75"). The same constant is the
    // minimum-fuzzy floor by design: a pure phonetic hit and a pure
    // borderline fuzzy hit land at the same published confidence.
    private const decimal PhoneticConfidence = 0.75m;

    // Cycle 3.5: strict less-than gap between top-1 and top-2 composite scores
    // that triggers Ambiguous. Plan-001 line 667 explicitly warns this is
    // 0.05m (decimal in [0,1]), NOT 5 (percentage). Two candidates landing
    // within this window are too close to call.
    private const decimal AmbiguousGap = 0.05m;

    // Cycle 3.5: maximum length of MatchResult.TopCandidates on an Ambiguous
    // result. Plan-001 line 665 mandates "top 3" cap. Smaller rosters publish
    // however many candidates qualified (minimum 2 — Ambiguous needs two).
    private const int TopCandidatesCap = 3;

    private readonly MatchingOptions _options;

    /// <summary>
    /// Test-only convenience constructor. Production code resolves
    /// <see cref="Matcher"/> via DI which provides the configured options.
    /// </summary>
    public Matcher() : this(Options.Create(new MatchingOptions()))
    {
    }

    public Matcher(IOptions<MatchingOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
    }

    /// <inheritdoc />
    public MatchResult Match(string written, IEnumerable<Candidate> roster)
        => Match(written, RosterIndex.Build(roster));

    /// <inheritdoc />
    public MatchResult Match(string written, RosterIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);

        var key = Normalizer.Prepare(written);

        // Tier 1 — exact dictionary lookup. Ambiguous never overrides Exact
        // (plan-001 line 661 + Cycle 3.5 orchestrator prompt).
        if (index.TryGet(key, out var hit))
        {
            return new MatchResult(
                Type: MatchType.Exact,
                Confidence: 1.0m,
                CandidateId: hit.Id,
                MatchedName: hit.FullName,
                TopCandidates: Array.Empty<TopCandidate>());
        }

        // Tiers 2 + 3 — score every candidate in one pass. For each candidate
        // we compute:
        //   • fuzzy gate metrics (best TokenSetRatio + best Levenshtein across
        //     full name and aliases)
        //   • phonetic primary-code match (full name OR any alias)
        //   • composite score = max(flooredFuzzyConfidence, phoneticHit ? 0.75 : 0)
        //     — the score used for Cycle 3.5's ambiguous-gate gap comparison.
        // The composite is 0 when neither the fuzzy nor the phonetic tier fires
        // for the candidate.
        var dmEncoder = new DoubleMetaphone();
        var inputPrimary = SafePrimary(dmEncoder, key);
        var ratioGateThreshold = (int)Math.Round(_options.FuzzyThreshold * 100m);

        var scored = new List<CandidateScore>(index.Candidates.Count);
        var sourceOrder = 0;
        foreach (var candidate in index.Candidates)
        {
            var (ratio, leven) = ScoreFuzzy(key, candidate);
            var phoneticHit = !string.IsNullOrEmpty(inputPrimary)
                && PhoneticMatches(dmEncoder, inputPrimary, candidate);

            var fuzzyGateMet = ratio >= ratioGateThreshold || leven <= _options.LevenshteinMax;

            decimal fuzzyComposite = 0m;
            if (fuzzyGateMet)
            {
                var rawConfidence = ratio / 100m;
                fuzzyComposite = rawConfidence < PublishConfidenceFloor
                    ? PublishConfidenceFloor
                    : rawConfidence;
            }
            var phoneticComposite = phoneticHit ? PhoneticConfidence : 0m;

            var composite = fuzzyComposite > phoneticComposite
                ? fuzzyComposite
                : phoneticComposite;

            scored.Add(new CandidateScore(
                Candidate: candidate,
                SourceOrder: sourceOrder++,
                FuzzyRatio: ratio,
                LevenDist: leven,
                FuzzyGateMet: fuzzyGateMet,
                PhoneticHit: phoneticHit,
                Composite: composite));
        }

        // Sort: composite desc, then source-iteration order asc. Source-order
        // gives a deterministic tiebreak for ties (plan-001 line 667's "ties at
        // position 3 handled" — and at any other position).
        scored.Sort((a, b) =>
        {
            var byComposite = b.Composite.CompareTo(a.Composite);
            return byComposite != 0 ? byComposite : a.SourceOrder.CompareTo(b.SourceOrder);
        });

        var top1 = scored.Count > 0 ? scored[0] : null;

        // No candidate cleared a tier → NoMatch. Per orchestrator step 4:
        // even with multiple sub-threshold candidates clustered, top-1 below
        // the configured FuzzyThreshold returns NoMatch (no Ambiguous, no
        // single-best). Composite is 0 when neither tier fires, OR 0.75 when
        // phonetic-only fires; the latter falls below a raised FuzzyThreshold
        // (e.g. 0.95) and must NOT publish a phonetic hit in that case.
        if (top1 is null || top1.Composite < _options.FuzzyThreshold)
        {
            return new MatchResult(
                Type: MatchType.NoMatch,
                Confidence: 0.0m,
                CandidateId: null,
                MatchedName: null,
                TopCandidates: Array.Empty<TopCandidate>());
        }

        // Cycle 3.5 — Ambiguous gate per orchestrator step 5. Requires:
        //   • top-2 exists,
        //   • top-2 composite ≥ FuzzyThreshold (top-1 ≥ FuzzyThreshold already
        //     enforced by the NoMatch early return above),
        //   • gap < AmbiguousGap (0.05m, STRICT less-than per plan-001 line 667).
        // The composite is `max(flooredFuzzyConfidence, phoneticHit ? 0.75 : 0)`,
        // so two pure-phonetic hits both at 0.75 (FuzzyThreshold=0.70 default)
        // gap 0.00 also qualify as Ambiguous — the gate is about distinguishability,
        // not which tier fired.
        if (scored.Count >= 2)
        {
            var top2 = scored[1];
            var gap = top1.Composite - top2.Composite;
            if (gap < AmbiguousGap && top2.Composite >= _options.FuzzyThreshold)
            {
                var topCount = Math.Min(TopCandidatesCap, scored.Count);
                var topList = new TopCandidate[topCount];
                for (var i = 0; i < topCount; i++)
                {
                    var s = scored[i];
                    topList[i] = new TopCandidate(
                        CandidateId: s.Candidate.Id,
                        MatchedName: s.Candidate.FullName,
                        Confidence: s.Composite);
                }
                return new MatchResult(
                    Type: MatchType.Ambiguous,
                    Confidence: top1.Composite,
                    CandidateId: top1.Candidate.Id,
                    MatchedName: top1.Candidate.FullName,
                    TopCandidates: topList);
            }
        }

        // Single best — fall back to the 3.3/3.4 result classification.
        // The composite-score path is consistent with the tier-specific
        // confidence rules: PhoneticFuzzy at max(fuzzy, 0.75), Fuzzy at
        // floored ratio, Phonetic at flat 0.75.
        if (top1.FuzzyGateMet && top1.PhoneticHit)
        {
            return new MatchResult(
                Type: MatchType.PhoneticFuzzy,
                Confidence: top1.Composite,
                CandidateId: top1.Candidate.Id,
                MatchedName: top1.Candidate.FullName,
                TopCandidates: Array.Empty<TopCandidate>());
        }

        if (top1.FuzzyGateMet)
        {
            return new MatchResult(
                Type: MatchType.Fuzzy,
                Confidence: top1.Composite,
                CandidateId: top1.Candidate.Id,
                MatchedName: top1.Candidate.FullName,
                TopCandidates: Array.Empty<TopCandidate>());
        }

        // Pure phonetic (fuzzy missed, phonetic fired). Composite == 0.75.
        return new MatchResult(
            Type: MatchType.Phonetic,
            Confidence: PhoneticConfidence,
            CandidateId: top1.Candidate.Id,
            MatchedName: top1.Candidate.FullName,
            TopCandidates: Array.Empty<TopCandidate>());
    }

    /// <summary>
    /// Computes the best (TokenSetRatio, Levenshtein) pair for
    /// <paramref name="candidate"/> against the normalized input <paramref name="key"/>.
    /// "Best" = highest ratio across full name + each alias; tied ratios
    /// broken by smallest Levenshtein distance. The Levenshtein returned is
    /// the minimum across all names (independent of which yielded the ratio)
    /// because the gates are evaluated independently.
    /// </summary>
    private static (int Ratio, int LevenDist) ScoreFuzzy(string key, Candidate candidate)
    {
        var fullNameNorm = Normalizer.Prepare(candidate.FullName);
        var bestRatio = Fuzz.TokenSetRatio(key, fullNameNorm);
        var bestLeven = Levenshtein.EditDistance(key, fullNameNorm);

        foreach (var alias in candidate.Aliases)
        {
            var aliasNorm = Normalizer.Prepare(alias);
            var aliasRatio = Fuzz.TokenSetRatio(key, aliasNorm);
            if (aliasRatio > bestRatio)
            {
                bestRatio = aliasRatio;
            }
            var aliasLeven = Levenshtein.EditDistance(key, aliasNorm);
            if (aliasLeven < bestLeven)
            {
                bestLeven = aliasLeven;
            }
        }

        return (bestRatio, bestLeven);
    }

    /// <summary>
    /// Per-candidate scoring snapshot used by <see cref="Match(string, RosterIndex)"/>
    /// to compute the Cycle 3.5 ambiguous-gate gap and the single-best fallback
    /// classification. Carries source-iteration order so ties sort deterministically.
    /// </summary>
    private sealed record CandidateScore(
        Candidate Candidate,
        int SourceOrder,
        int FuzzyRatio,
        int LevenDist,
        bool FuzzyGateMet,
        bool PhoneticHit,
        decimal Composite);

    /// <summary>
    /// Returns <c>true</c> when <paramref name="candidate"/>'s normalized full
    /// name or any normalized alias produces a Double Metaphone primary code
    /// equal to <paramref name="inputPrimary"/>. Empty per-candidate codes are
    /// rejected — see <see cref="SafePrimary"/> for the rationale.
    /// </summary>
    private static bool PhoneticMatches(DoubleMetaphone encoder, string inputPrimary, Candidate candidate)
    {
        var fullNameNorm = Normalizer.Prepare(candidate.FullName);
        var fullNamePrimary = SafePrimary(encoder, fullNameNorm);
        if (!string.IsNullOrEmpty(fullNamePrimary)
            && string.Equals(inputPrimary, fullNamePrimary, StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var alias in candidate.Aliases)
        {
            var aliasNorm = Normalizer.Prepare(alias);
            var aliasPrimary = SafePrimary(encoder, aliasNorm);
            if (!string.IsNullOrEmpty(aliasPrimary)
                && string.Equals(inputPrimary, aliasPrimary, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns the Double Metaphone primary code for <paramref name="value"/>,
    /// or an empty string when the input is empty or encodes to empty (which
    /// the algorithm produces for purely non-alphabetic input). Wrapping the
    /// raw <see cref="DoubleMetaphone.BuildKey"/> call lets the caller treat
    /// "no usable code" as a uniform empty sentinel.
    /// </summary>
    private static string SafePrimary(DoubleMetaphone encoder, string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return encoder.BuildKey(value) ?? string.Empty;
    }
}
