namespace UNDI.Api.Matching;

/// <summary>
/// Result of a post-match group-policy check. <see cref="Violated"/> is
/// <see langword="true"/> when the matched candidate's <see cref="CandidateGroups"/>
/// do not satisfy <see cref="RequiredGroup"/>.
/// </summary>
/// <remarks>
/// Flow by policy:
/// <list type="bullet">
///   <item>
///     <b>Strict</b> — <see cref="GroupFilterService"/> pre-filters candidates
///     before OCR/matching, so a violation here can only be produced by an
///     empty-groups candidate that was passed through the pre-filter (the
///     <c>candidate_eligible_for_category</c> rule admits empty-groups candidates
///     unconditionally). In practice this path is rare.
///   </item>
///   <item>
///     <b>Permissive</b> — all roster candidates are sent to the matcher
///     unfiltered. A group mismatch is detected post-match and routes the cell
///     to <c>NeedsReview</c> so a human reviewer can confirm or override.
///   </item>
/// </list>
/// <see cref="CandidateGroups"/> is defensively copied by <see cref="Violation"/>
/// so downstream UI consumers (later cycles) get a stable snapshot that cannot
/// be mutated by the caller after the check is constructed.
/// Use the factory methods <see cref="Ok"/> and <see cref="Violation"/> rather
/// than the primary constructor.
/// </remarks>
public readonly record struct GroupCheck(
    bool Violated,
    string? RequiredGroup,
    string[]? CandidateGroups)
{
    /// <summary>Returns a <see cref="GroupCheck"/> indicating no violation.</summary>
    public static GroupCheck Ok() => new(false, null, null);

    /// <summary>
    /// Returns a <see cref="GroupCheck"/> indicating a violation: the matched
    /// candidate belongs to <paramref name="candidateGroups"/> but the category
    /// requires <paramref name="requiredGroup"/>. <paramref name="candidateGroups"/>
    /// is defensively copied so the resulting struct holds a snapshot independent
    /// of the caller's array.
    /// </summary>
    public static GroupCheck Violation(string requiredGroup, string[] candidateGroups)
    {
        ArgumentNullException.ThrowIfNull(requiredGroup);
        ArgumentNullException.ThrowIfNull(candidateGroups);
        return new(true, requiredGroup, (string[])candidateGroups.Clone());
    }
}
