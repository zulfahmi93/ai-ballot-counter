using FluentAssertions;
using UNDI.Api.Matching;
using UNDI.Api.Persistence.Enums;
using MatchType = UNDI.Api.Matching.MatchType;

namespace UNDI.Api.Tests.Matching;

public sealed class RoutingServiceTests
{
    [Theory]
    [InlineData(0.90, MatchType.Exact,     false, false, BallotCellStatus.Accepted,    null)]
    [InlineData(0.70, MatchType.Fuzzy,     false, false, BallotCellStatus.NeedsReview, null)]
    [InlineData(0.50, MatchType.Fuzzy,     false, false, BallotCellStatus.NeedsReview, null)]
    [InlineData(0.0,  MatchType.NoMatch,   false, false, BallotCellStatus.Rosak,       RosakReason.NoMatch)]
    [InlineData(0.0,  MatchType.NoMatch,   true,  false, BallotCellStatus.Rosak,       RosakReason.Illegible)]
    [InlineData(0.0,  MatchType.NoMatch,   false, true,  BallotCellStatus.Rosak,       RosakReason.MultiName)]
    [InlineData(0.80, MatchType.Ambiguous, false, false, BallotCellStatus.NeedsReview, null)]
    public void Route_ExpectedStatus(
        decimal conf, MatchType matchType, bool rosak, bool multiName,
        BallotCellStatus expectedStatus, RosakReason? expectedReason)
    {
        var match = new MatchResult(
            Type: matchType,
            Confidence: conf,
            CandidateId: matchType == MatchType.NoMatch ? null : Guid.NewGuid(),
            MatchedName: matchType == MatchType.NoMatch ? null : "Stub",
            TopCandidates: Array.Empty<TopCandidate>());

        var (status, reason) = RoutingService.Route(
            match, GroupCheck.Ok(), GroupPolicy.Strict, rosak, multiName, new MatchingOptions());

        status.Should().Be(expectedStatus);
        reason.Should().Be(expectedReason);
    }

    // ── Cycle 3.8 — group-violation routing ──────────────────────────────────

    [Fact]
    public void Route_GroupViolation_Permissive_NeedsReview()
    {
        // Permissive mode: OCR matched an SUV candidate in a Sedan category.
        // GroupFilterService returned all candidates unfiltered → match found →
        // group violation detected post-match → cell routes to NeedsReview.
        var match = new MatchResult(
            Type: MatchType.Exact,
            Confidence: 0.95m,
            CandidateId: Guid.NewGuid(),
            MatchedName: "Candidate SUV",
            TopCandidates: Array.Empty<TopCandidate>());

        var groupCheck = GroupCheck.Violation(
            requiredGroup: "Sedan",
            candidateGroups: new[] { "SUV" });

        var (status, reason) = RoutingService.Route(
            match, groupCheck, GroupPolicy.Permissive, false, false, new MatchingOptions());

        status.Should().Be(BallotCellStatus.NeedsReview);
        reason.Should().BeNull();
    }

    [Fact]
    public void Route_GroupViolation_Strict_Rosak()
    {
        // Strict mode: candidates are pre-filtered by GroupFilterService.
        // This code path only fires for empty-groups candidates that slipped
        // through the pre-filter (the eligibility rule admits them unconditionally).
        var match = new MatchResult(
            Type: MatchType.Exact,
            Confidence: 0.95m,
            CandidateId: Guid.NewGuid(),
            MatchedName: "Candidate Empty",
            TopCandidates: Array.Empty<TopCandidate>());

        var groupCheck = GroupCheck.Violation(
            requiredGroup: "Sedan",
            candidateGroups: Array.Empty<string>());

        var (status, reason) = RoutingService.Route(
            match, groupCheck, GroupPolicy.Strict, false, false, new MatchingOptions());

        status.Should().Be(BallotCellStatus.Rosak);
        reason.Should().Be(RosakReason.GroupViolation);
    }

    [Fact]
    public void Route_NoGroupViolation_HappyPath_Pin()
    {
        // Regression pin: when GroupCheck is Ok(), the Cycle 3.7 AcceptConfidenceFloor
        // path must be unaffected regardless of which GroupPolicy is passed.
        var match = new MatchResult(
            Type: MatchType.Exact,
            Confidence: 0.90m,
            CandidateId: Guid.NewGuid(),
            MatchedName: "Candidate OK",
            TopCandidates: Array.Empty<TopCandidate>());

        var groupCheck = GroupCheck.Ok();

        var (status, reason) = RoutingService.Route(
            match, groupCheck, GroupPolicy.Strict, false, false, new MatchingOptions());

        status.Should().Be(BallotCellStatus.Accepted);
        reason.Should().BeNull();
    }
}
