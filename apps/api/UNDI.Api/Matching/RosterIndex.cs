using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Matching;

/// <summary>
/// A pre-computed lookup structure over a candidate roster.
/// Build once per election load; pass to <see cref="IMatcher.Match(string, RosterIndex)"/>
/// for O(1) exact lookups and efficient fuzzy/phonetic scans (later cycles).
/// Cycle 3.1: exact lookup by normalized full name + alias only.
/// </summary>
public sealed class RosterIndex
{
    // Normalized key (full name OR alias) → source candidate.
    // First-wins on normalized-key collision; later cycles handle disambiguation.
    private readonly Dictionary<string, Candidate> _byKey;

    // Materialized roster — used by fuzzy/phonetic tiers that must score every
    // candidate (Cycle 3.3+), not just probe a key. Kept internal so the
    // public surface stays unchanged.
    private readonly IReadOnlyList<Candidate> _candidates;

    private RosterIndex(Dictionary<string, Candidate> byKey, IReadOnlyList<Candidate> candidates)
    {
        _byKey = byKey;
        _candidates = candidates;
    }

    /// <summary>
    /// All candidates in the roster, in source order. Used by fuzzy/phonetic
    /// match tiers that must score against every candidate. Internal — callers
    /// outside the matching pipeline should not depend on iteration order.
    /// </summary>
    internal IReadOnlyList<Candidate> Candidates => _candidates;

    /// <summary>
    /// Builds a <see cref="RosterIndex"/> from <paramref name="roster"/>.
    /// Each candidate contributes its normalized full name plus one entry per
    /// normalized alias. Collisions (two candidates sharing a normalized key)
    /// resolve first-wins.
    /// </summary>
    public static RosterIndex Build(IEnumerable<Candidate> roster)
    {
        ArgumentNullException.ThrowIfNull(roster);

        var byKey = new Dictionary<string, Candidate>(StringComparer.Ordinal);
        var candidates = new List<Candidate>();

        foreach (var candidate in roster)
        {
            candidates.Add(candidate);

            // First-wins on normalized-key collision; later cycles handle disambiguation.
            var fullNameKey = Normalizer.Prepare(candidate.FullName);
            byKey.TryAdd(fullNameKey, candidate);

            foreach (var alias in candidate.Aliases)
            {
                var aliasKey = Normalizer.Prepare(alias);
                byKey.TryAdd(aliasKey, candidate);
            }
        }

        return new RosterIndex(byKey, candidates);
    }

    /// <summary>
    /// Attempts to resolve <paramref name="normalizedKey"/> to a candidate.
    /// The key must already be normalized via <see cref="Normalizer.Prepare"/>.
    /// </summary>
    internal bool TryGet(string normalizedKey, out Candidate match)
        => _byKey.TryGetValue(normalizedKey, out match!);
}
