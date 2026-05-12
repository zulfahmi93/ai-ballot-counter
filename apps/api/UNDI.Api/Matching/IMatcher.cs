using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Matching;

/// <summary>
/// Matches a single written name against a candidate roster and returns a typed
/// <see cref="MatchResult"/> with confidence score, match type, and a top-candidates
/// shortlist for ambiguous or near-miss results.
/// </summary>
public interface IMatcher
{
    /// <summary>
    /// Matches <paramref name="written"/> against a raw <paramref name="roster"/>.
    /// Builds a <see cref="RosterIndex"/> internally on each call; prefer the
    /// <see cref="Match(string, RosterIndex)"/> overload when matching many names
    /// against the same roster.
    /// </summary>
    MatchResult Match(string written, IEnumerable<Candidate> roster);

    /// <summary>
    /// Matches <paramref name="written"/> against a pre-computed <paramref name="index"/>.
    /// Use this overload inside request handlers where the index is built once per
    /// election load and cached.
    /// </summary>
    MatchResult Match(string written, RosterIndex index);
}
