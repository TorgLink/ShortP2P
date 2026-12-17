using ShortP2P.MessengerServer.Contracts;

namespace ShortP2P.MessengerServer.Tests.Groups;

public class GroupQuorumRulesTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    [InlineData(7, 4)]
    [InlineData(8, 6)]
    public void RequiredApprovals_MatchesSection5(int n, int required) =>
        Assert.Equal(required, GroupQuorumRules.RequiredApprovals(n));

    [Fact]
    public void IsQuorumMet_N0_AlwaysTrueWithZeroVotes() =>
        Assert.True(GroupQuorumRules.IsQuorumMet(0, 0));
}
