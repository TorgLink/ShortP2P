using ShortP2P.MessengerServer.Contracts;

namespace ShortP2P.Client.Tests;

public class GroupQuorumRulesClientTests
{
    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(1, 1, true)]
    [InlineData(1, 0, false)]
    [InlineData(3, 2, true)]
    [InlineData(3, 1, false)]
    [InlineData(8, 6, true)]
    [InlineData(8, 5, false)]
    public void IsQuorumMet_MatchesThresholds(int n, int votes, bool expected) =>
        Assert.Equal(expected, GroupQuorumRules.IsQuorumMet(n, votes));
}
