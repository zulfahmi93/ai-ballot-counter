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

        var (status, reason) = RoutingService.Route(match, rosak, multiName, new MatchingOptions());

        status.Should().Be(expectedStatus);
        reason.Should().Be(expectedReason);
    }
}
