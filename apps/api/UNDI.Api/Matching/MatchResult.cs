namespace UNDI.Api.Matching;

/// <summary>
/// The result returned by <see cref="IMatcher.Match"/> for a single written name.
/// Confidence is a decimal in [0.0, 1.0]: 1.0 = certain exact match, 0.0 = no match.
/// </summary>
public sealed record MatchResult(
    MatchType Type,
    decimal Confidence,
    Guid? CandidateId,
    string? MatchedName,
    IReadOnlyList<TopCandidate> TopCandidates);

/// <summary>
/// A single entry in the ordered shortlist returned with <see cref="MatchResult"/>.
/// Used for Ambiguous and Fuzzy result types where multiple candidates score above
/// the rejection threshold.
/// </summary>
public sealed record TopCandidate(
    Guid CandidateId,
    string? MatchedName,
    decimal Confidence);
