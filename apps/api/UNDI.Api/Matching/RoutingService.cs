using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Matching;

/// <remarks>
/// rosak_reason values (set only when status = 'rosak'):
///   group_violation — strict-mode candidate written but candidate's groups
///                     do not satisfy category.required_group; OR permissive
///                     mode matched a candidate whose groups violate it.
///   no_match        — handwriting did not match any eligible candidate
///                     above confidence threshold; reviewer must resolve.
///   illegible       — OCR could not read the cell at all (scribbles,
///                     crossing-out, blank-but-not-empty smudges).
///   empty_required  — cell is empty but the category is marked required.
///   multi_name      — more than one distinct candidate name written in
///                     the cell; reviewer must pick one or mark rosak.
///
/// rosak_reason_matches_status: rosak rows MUST have rosak_reason;
/// non-rosak rows MUST NOT have rosak_reason.
/// </remarks>
public static class RoutingService
{
    /// <summary>
    /// Routes a <see cref="MatchResult"/> + post-match <see cref="GroupCheck"/>
    /// to the cell status and optional <see cref="RosakReason"/>. Merges the
    /// Cycle 3.7 confidence-routing table with the Cycle 3.8 group-policy gate
    /// into a single priority order:
    /// <list type="number">
    ///   <item>rosak == true → (Rosak, Illegible)</item>
    ///   <item>multiName == true → (Rosak, MultiName)</item>
    ///   <item>groupCheck.Violated == true:
    ///     <list type="bullet">
    ///       <item><b>Strict</b> → (Rosak, GroupViolation). In practice this
    ///         path only fires on empty-groups candidates that slipped through
    ///         <see cref="GroupFilterService"/>'s pre-filter — the
    ///         <c>candidate_eligible_for_category</c> rule admits empty-groups
    ///         candidates unconditionally, so they reach the matcher and may
    ///         match a written name in a category that requires a group.</item>
    ///       <item><b>Permissive</b> → (NeedsReview, null). Candidates are not
    ///         pre-filtered; the UI shows a violation badge and a reviewer
    ///         resolves the cell.</item>
    ///     </list>
    ///   </item>
    ///   <item>match.Type == NoMatch → (Rosak, NoMatch)</item>
    ///   <item>match.Type == Ambiguous → (NeedsReview, null)</item>
    ///   <item>match.Confidence &gt;= options.AcceptConfidenceFloor → (Accepted, null)</item>
    ///   <item>else → (NeedsReview, null)</item>
    /// </list>
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="policy"/> is not a recognised
    /// <see cref="GroupPolicy"/> value and the group check is violated.
    /// </exception>
    public static (BallotCellStatus Status, RosakReason? Reason) Route(
        MatchResult match,
        GroupCheck groupCheck,
        GroupPolicy policy,
        bool rosak,
        bool multiName,
        MatchingOptions options)
    {
        if (rosak)
        {
            return (BallotCellStatus.Rosak, RosakReason.Illegible);
        }

        if (multiName)
        {
            return (BallotCellStatus.Rosak, RosakReason.MultiName);
        }

        if (groupCheck.Violated)
        {
            if (policy == GroupPolicy.Strict)
            {
                return (BallotCellStatus.Rosak, RosakReason.GroupViolation);
            }

            if (policy == GroupPolicy.Permissive)
            {
                return (BallotCellStatus.NeedsReview, null);
            }

            throw new ArgumentOutOfRangeException(
                nameof(policy), policy, "Unrecognised GroupPolicy");
        }

        // No group violation — Cycle 3.7 confidence-routing table.
        return (match.Type, match.Confidence) switch
        {
            (MatchType.NoMatch, _)
                => (BallotCellStatus.Rosak, RosakReason.NoMatch),

            (MatchType.Ambiguous, _)
                => (BallotCellStatus.NeedsReview, null),

            (_, decimal conf) when conf >= options.AcceptConfidenceFloor
                => (BallotCellStatus.Accepted, null),

            _
                => (BallotCellStatus.NeedsReview, null),
        };
    }
}
