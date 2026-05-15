using UNDI.Api.Persistence.Entities;

namespace UNDI.Api.Matching;

/// <summary>
/// A precomputed view of a <see cref="Candidate"/> for efficient matching.
/// <see cref="RosterIndex.Build"/> materializes one entry per candidate;
/// <see cref="Matcher.Match(string, RosterIndex)"/> reads from
/// <see cref="RosterIndex.IndexedCandidates"/> instead of recomputing
/// normalization and phonetic codes on every scan.
/// Architect §10 — Cycle 3.9 (locked).
/// </summary>
internal sealed record IndexedCandidate(
    /// <summary>The original <see cref="Candidate"/> entity.</summary>
    Candidate Source,

    /// <summary><see cref="Normalizer.Prepare"/> applied to <see cref="Candidate.FullName"/>.</summary>
    string NormalizedFullName,

    /// <summary><see cref="Normalizer.Prepare"/> applied to each alias, in source order.</summary>
    IReadOnlyList<string> NormalizedAliases,

    /// <summary>Double Metaphone primary code for <see cref="NormalizedFullName"/>. Empty when not encodable.</summary>
    string FullNamePrimary,

    /// <summary>Double Metaphone primary codes for each alias, parallel to <see cref="NormalizedAliases"/>.</summary>
    IReadOnlyList<string> AliasPrimaries);
