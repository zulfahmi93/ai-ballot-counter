using FuzzySharp;
using Microsoft.Extensions.Options;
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
/// <see cref="MatchingOptions.LevenshteinMax"/>; phonetic (3.4) and ambiguity (3.5)
/// tiers will compose on top.
/// </summary>
internal sealed class Matcher : IMatcher
{
    // Lower bound on published Fuzzy confidence (architect §5 — Confidence ∈ [0,1];
    // we reserve [PublishConfidenceFloor, 1.0) for Fuzzy and 1.0 for Exact).
    // 0.75m matches plan-001 line 615's locked RED test floor.
    private const decimal PublishConfidenceFloor = 0.75m;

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

        if (ratioGateMet || levenGateMet)
        {
            var rawConfidence = bestRatio / 100m;
            // Floor borderline fuzzy hits at PublishConfidenceFloor so a
            // raw ratio of 0.71 still publishes >= 0.75 (architect §5).
            var confidence = rawConfidence < PublishConfidenceFloor
                ? PublishConfidenceFloor
                : rawConfidence;

            return new MatchResult(
                Type: MatchType.Fuzzy,
                Confidence: confidence,
                CandidateId: bestCandidate!.Id,
                MatchedName: bestCandidate.FullName,
                TopCandidates: Array.Empty<TopCandidate>());
        }

        return new MatchResult(
            Type: MatchType.NoMatch,
            Confidence: 0.0m,
            CandidateId: null,
            MatchedName: null,
            TopCandidates: Array.Empty<TopCandidate>());
    }
}
