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
    /// Routes a <see cref="MatchResult"/> to the cell status and optional rosak
    /// reason using the Cycle 3.7 priority table. Priority order:
    /// <list type="number">
    ///   <item>rosak == true → (Rosak, Illegible)</item>
    ///   <item>multiName == true → (Rosak, MultiName)</item>
    ///   <item>match.Type == NoMatch → (Rosak, NoMatch)</item>
    ///   <item>match.Type == Ambiguous → (NeedsReview, null)</item>
    ///   <item>match.Confidence &gt;= options.AcceptConfidenceFloor → (Accepted, null)</item>
    ///   <item>else → (NeedsReview, null)</item>
    /// </list>
    /// </summary>
    public static (BallotCellStatus Status, RosakReason? Reason) Route(
        MatchResult match, bool rosak, bool multiName, MatchingOptions options)
        => (rosak, multiName, match.Type, match.Confidence) switch
        {
            (true, _, _, _)
                => (BallotCellStatus.Rosak, RosakReason.Illegible),

            (_, true, _, _)
                => (BallotCellStatus.Rosak, RosakReason.MultiName),

            (_, _, MatchType.NoMatch, _)
                => (BallotCellStatus.Rosak, RosakReason.NoMatch),

            (_, _, MatchType.Ambiguous, _)
                => (BallotCellStatus.NeedsReview, null),

            (_, _, _, decimal conf) when conf >= options.AcceptConfidenceFloor
                => (BallotCellStatus.Accepted, null),

            _
                => (BallotCellStatus.NeedsReview, null),
        };
}
