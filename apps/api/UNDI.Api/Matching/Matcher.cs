using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Matching;

/// <summary>
/// Production implementation of <see cref="IMatcher"/>.
/// Registered as <c>AddSingleton&lt;IMatcher, Matcher&gt;()</c> in Program.cs.
/// Cycle 3.1: exact lookup against the normalized roster index. Fuzzy (3.3),
/// phonetic (3.4) and ambiguity (3.5) tiers will compose on top of this path.
/// </summary>
internal sealed class Matcher : IMatcher
{
    /// <inheritdoc />
    public MatchResult Match(string written, IEnumerable<Candidate> roster)
        => Match(written, RosterIndex.Build(roster));

    /// <inheritdoc />
    public MatchResult Match(string written, RosterIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);

        var key = Normalizer.Prepare(written);

        if (index.TryGet(key, out var hit))
        {
            return new MatchResult(
                Type: MatchType.Exact,
                Confidence: 1.0m,
                CandidateId: hit.Id,
                MatchedName: hit.FullName,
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
