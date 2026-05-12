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

        // Tier 1 — exact dictionary lookup.
        if (index.TryGet(key, out var hit))
        {
            return new MatchResult(
                Type: MatchType.Exact,
                Confidence: 1.0m,
                CandidateId: hit.Id,
                MatchedName: hit.FullName,
                TopCandidates: Array.Empty<TopCandidate>());
        }

        // Tier 2 — fuzzy fallback. Score every candidate's normalized full name +
        // each normalized alias; keep the best (candidate, ratio, levenDist) tuple.
        Candidate? bestCandidate = null;
        var bestRatio = 0;
        var bestLevenDist = int.MaxValue;

        foreach (var candidate in index.Candidates)
        {
            var fullNameNorm = Normalizer.Prepare(candidate.FullName);
            var fullNameRatio = Fuzz.TokenSetRatio(key, fullNameNorm);
            var fullNameLeven = Levenshtein.EditDistance(key, fullNameNorm);

            var candidateRatio = fullNameRatio;
            var candidateLeven = fullNameLeven;

            foreach (var alias in candidate.Aliases)
            {
                var aliasNorm = Normalizer.Prepare(alias);
                var aliasRatio = Fuzz.TokenSetRatio(key, aliasNorm);
                if (aliasRatio > candidateRatio)
                {
                    candidateRatio = aliasRatio;
                }
                var aliasLeven = Levenshtein.EditDistance(key, aliasNorm);
                if (aliasLeven < candidateLeven)
                {
                    candidateLeven = aliasLeven;
                }
            }

            // Beat the current best on ratio; ties broken by smaller Levenshtein.
            if (candidateRatio > bestRatio ||
                (candidateRatio == bestRatio && candidateLeven < bestLevenDist))
            {
                bestRatio = candidateRatio;
                bestLevenDist = candidateLeven;
                bestCandidate = candidate;
            }
        }

        // Plan-001 line 621: TokenSetRatio OR Levenshtein qualifies. The token-set
        // gate is FuzzyThreshold; the Levenshtein gate is LevenshteinMax (both
        // configurable via MatchingOptions). Either path triggers a Fuzzy hit.
        var ratioGateMet = bestCandidate is not null
            && bestRatio >= (int)Math.Round(_options.FuzzyThreshold * 100m);
        var levenGateMet = bestCandidate is not null
            && bestLevenDist <= _options.LevenshteinMax;
        var fuzzyHit = ratioGateMet || levenGateMet;

        // Tier 3 — phonetic via Double Metaphone primary-code equality.
        // Runs independently of the fuzzy outcome so we can detect the
        // "fuzzy AND phonetic both fire for the same candidate" case and
        // publish MatchType.PhoneticFuzzy (plan-001 line 644). Empty primary
        // codes never hit (some inputs encode to "" — e.g. pure digits —
        // which would otherwise collide with every other empty-code candidate).
        var dmEncoder = new DoubleMetaphone();
        var inputPrimary = SafePrimary(dmEncoder, key);

        Candidate? phoneticHit = null;
        if (!string.IsNullOrEmpty(inputPrimary))
        {
            foreach (var candidate in index.Candidates)
            {
                if (PhoneticMatches(dmEncoder, inputPrimary, candidate))
                {
                    phoneticHit = candidate;
                    break;
                }
            }
        }

        if (fuzzyHit)
        {
            var rawConfidence = bestRatio / 100m;
            // Floor borderline fuzzy hits at PublishConfidenceFloor so a
            // raw ratio of 0.71 still publishes >= 0.75 (architect §5).
            var fuzzyConfidence = rawConfidence < PublishConfidenceFloor
                ? PublishConfidenceFloor
                : rawConfidence;

            // PhoneticFuzzy upgrade: only when phonetic ALSO matches the SAME
            // candidate the fuzzy tier picked. A phonetic hit on a different
            // candidate doesn't upgrade — the two tiers disagreed on identity,
            // so we keep the higher-precision fuzzy outcome. Confidence is
            // max(fuzzyConfidence, PhoneticConfidence) per the implementer rule
            // documented in apps/docs/cycles/3.4.md.
            if (phoneticHit is not null && phoneticHit.Id == bestCandidate!.Id)
            {
                var combinedConfidence = fuzzyConfidence > PhoneticConfidence
                    ? fuzzyConfidence
                    : PhoneticConfidence;

                return new MatchResult(
                    Type: MatchType.PhoneticFuzzy,
                    Confidence: combinedConfidence,
                    CandidateId: bestCandidate.Id,
                    MatchedName: bestCandidate.FullName,
                    TopCandidates: Array.Empty<TopCandidate>());
            }

            return new MatchResult(
                Type: MatchType.Fuzzy,
                Confidence: fuzzyConfidence,
                CandidateId: bestCandidate!.Id,
                MatchedName: bestCandidate.FullName,
                TopCandidates: Array.Empty<TopCandidate>());
        }

        if (phoneticHit is not null)
        {
            return new MatchResult(
                Type: MatchType.Phonetic,
                Confidence: PhoneticConfidence,
                CandidateId: phoneticHit.Id,
                MatchedName: phoneticHit.FullName,
                TopCandidates: Array.Empty<TopCandidate>());
        }

        return new MatchResult(
            Type: MatchType.NoMatch,
            Confidence: 0.0m,
            CandidateId: null,
            MatchedName: null,
            TopCandidates: Array.Empty<TopCandidate>());
    }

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
