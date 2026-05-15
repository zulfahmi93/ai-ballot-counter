using Phonix;
using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Matching;

/// <summary>
/// A pre-computed lookup structure over a candidate roster.
/// Build once per election load; pass to <see cref="IMatcher.Match(string, RosterIndex)"/>
/// for O(1) exact lookups and efficient fuzzy/phonetic scans (later cycles).
/// Cycle 3.1: exact lookup by normalized full name + alias only.
/// Cycle 3.9: <see cref="IndexedCandidates"/> precomputes normalized names and
/// Double Metaphone primary codes so <see cref="Matcher"/> does not re-compute
/// them on every candidate scan.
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

    // Precomputed indexed candidates (Cycle 3.9). Parallel to _candidates in source order.
    private readonly IReadOnlyList<IndexedCandidate> _indexedCandidates;

    private RosterIndex(
        Dictionary<string, Candidate> byKey,
        IReadOnlyList<Candidate> candidates,
        IReadOnlyList<IndexedCandidate> indexedCandidates)
    {
        _byKey = byKey;
        _candidates = candidates;
        _indexedCandidates = indexedCandidates;
    }

    /// <summary>
    /// All candidates in the roster, in source order. Used by fuzzy/phonetic
    /// match tiers that must score against every candidate. Internal — callers
    /// outside the matching pipeline should not depend on iteration order.
    /// </summary>
    internal IReadOnlyList<Candidate> Candidates => _candidates;

    /// <summary>
    /// Precomputed indexed view of each candidate in source order.
    /// Each entry carries normalized names and Double Metaphone primary codes
    /// so <see cref="Matcher"/> avoids redundant computation per scan.
    /// Architect §10 — Cycle 3.9 (locked).
    /// </summary>
    internal IReadOnlyList<IndexedCandidate> IndexedCandidates => _indexedCandidates;

    /// <summary>
    /// Builds a <see cref="RosterIndex"/> from <paramref name="roster"/>.
    /// Each candidate contributes its normalized full name plus one entry per
    /// normalized alias. Collisions (two candidates sharing a normalized key)
    /// resolve first-wins.
    /// Cycle 3.9: also precomputes <see cref="IndexedCandidates"/> with
    /// normalized names and Double Metaphone primary codes.
    /// </summary>
    public static RosterIndex Build(IEnumerable<Candidate> roster)
    {
        ArgumentNullException.ThrowIfNull(roster);

        var byKey = new Dictionary<string, Candidate>(StringComparer.Ordinal);
        var candidates = new List<Candidate>();
        var indexed = new List<IndexedCandidate>();
        var dmEncoder = new DoubleMetaphone();

        foreach (var candidate in roster)
        {
            candidates.Add(candidate);

            // Exact-lookup keys (unchanged from Cycle 3.1).
            var fullNameKey = Normalizer.Prepare(candidate.FullName);
            byKey.TryAdd(fullNameKey, candidate);

            foreach (var alias in candidate.Aliases)
            {
                var aliasKey = Normalizer.Prepare(alias);
                byKey.TryAdd(aliasKey, candidate);
            }

            // Cycle 3.9: precompute normalized names + DM primaries for this candidate.
            var normalizedAliases = new List<string>(candidate.Aliases.Length);
            var aliasPrimaries = new List<string>(candidate.Aliases.Length);

            foreach (var alias in candidate.Aliases)
            {
                var normAlias = Normalizer.Prepare(alias);
                normalizedAliases.Add(normAlias);
                aliasPrimaries.Add(SafePrimary(dmEncoder, normAlias));
            }

            indexed.Add(new IndexedCandidate(
                Source: candidate,
                NormalizedFullName: fullNameKey,
                NormalizedAliases: normalizedAliases,
                FullNamePrimary: SafePrimary(dmEncoder, fullNameKey),
                AliasPrimaries: aliasPrimaries));
        }

        return new RosterIndex(byKey, candidates, indexed);
    }

    /// <summary>
    /// Attempts to resolve <paramref name="normalizedKey"/> to a candidate.
    /// The key must already be normalized via <see cref="Normalizer.Prepare"/>.
    /// </summary>
    internal bool TryGet(string normalizedKey, out Candidate match)
        => _byKey.TryGetValue(normalizedKey, out match!);

    /// <summary>
    /// Returns the Double Metaphone primary code for <paramref name="value"/>,
    /// or an empty string when the input is empty or encodes to empty.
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
