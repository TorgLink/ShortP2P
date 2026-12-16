using ShortP2P.Client.Groups.Engine;
using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Tests.Groups;

public class GroupQuorumTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    // 3..7: simple majority floor(N/2)+1
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    [InlineData(5, 3)]
    [InlineData(6, 4)]
    [InlineData(7, 4)]
    // ≥8: floor(N×ThreeQuartersFraction)
    [InlineData(8, 6)]
    [InlineData(9, 6)]
    [InlineData(10, 7)]
    public void RequiredApprovals_matches_spec(int n, int expected) =>
        Assert.Equal(expected, GroupQuorum.RequiredApprovals(n));

    [Fact]
    public void BuildDenominator_excludes_bots_initiator_and_unpinged()
    {
        var groupId = Guid.NewGuid();
        var state = new GroupActualState
        {
            GroupId = groupId,
            UserId = 1,
            OwnerNetworkId = "owner",
            Members =
            [
                Mem(groupId, "owner", GroupRole.Owner),
                Mem(groupId, "a", GroupRole.Member),
                Mem(groupId, "b", GroupRole.Member),
                Mem(groupId, "bot", GroupRole.Member, isBot: true),
                Mem(groupId, "banned", GroupRole.Member, status: GroupMemberStatus.Banned),
                Mem(groupId, "cold", GroupRole.Member)
            ]
        };

        var pinged = new HashSet<string>(StringComparer.Ordinal) { "a", "b", "bot", "banned", "cold" };
        // cold will be included only if Active+human+pinged — yes cold is Active human pinged.
        // Remove cold from pinged to simulate offline:
        pinged.Remove("cold");

        var n = GroupQuorum.BuildDenominator(state, initiatorNetworkId: "owner", pinged);
        Assert.Equal(new[] { "a", "b" }, n.OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void HasQuorum_N0_auto_confirms()
    {
        var groupId = Guid.NewGuid();
        var state = new GroupActualState
        {
            GroupId = groupId,
            UserId = 1,
            OwnerNetworkId = "owner",
            Members = [Mem(groupId, "owner", GroupRole.Owner)]
        };
        var cr = new GroupChangeRequest
        {
            ChangeRequestId = Guid.NewGuid(),
            GroupId = groupId,
            ChangeType = GroupChangeType.SetName,
            InitiatorNetworkId = "owner",
            ChangeData = new GroupChangeData { Name = "G" },
            CreateUtc = DateTime.UtcNow
        };

        Assert.True(GroupQuorum.HasQuorum(state, cr, new HashSet<string>(), out var n, out var req, out var votes));
        Assert.Equal(0, n);
        Assert.Equal(0, req);
        Assert.Equal(0, votes);
    }

    [Fact]
    public void Vote_from_unpinged_Active_human_still_counts()
    {
        var groupId = Guid.NewGuid();
        var state = new GroupActualState
        {
            GroupId = groupId,
            UserId = 1,
            OwnerNetworkId = "owner",
            Members =
            [
                Mem(groupId, "owner", GroupRole.Owner),
                Mem(groupId, "a", GroupRole.Member),
                Mem(groupId, "b", GroupRole.Member),
                Mem(groupId, "c", GroupRole.Member)
            ]
        };
        // Only a and b pinged → N=2 → need 2. Vote from cold c still counts.
        var pinged = new HashSet<string>(StringComparer.Ordinal) { "a", "b" };
        var cr = new GroupChangeRequest
        {
            ChangeRequestId = Guid.NewGuid(),
            GroupId = groupId,
            ChangeType = GroupChangeType.SetName,
            InitiatorNetworkId = "owner",
            ChangeData = new GroupChangeData { Name = "G" },
            CreateUtc = DateTime.UtcNow,
            Votes =
            [
                new GroupChangeVote
                {
                    ChangeRequestId = Guid.Empty,
                    VoterNetworkId = "c",
                    VotedUtc = DateTime.UtcNow
                },
                new GroupChangeVote
                {
                    ChangeRequestId = Guid.Empty,
                    VoterNetworkId = "a",
                    VotedUtc = DateTime.UtcNow
                }
            ]
        };

        Assert.True(GroupQuorum.HasQuorum(state, cr, pinged, out var n, out var req, out var votes));
        Assert.Equal(2, n);
        Assert.Equal(2, req);
        Assert.Equal(2, votes);
    }

    private static GroupMembership Mem(
        Guid groupId,
        string networkId,
        GroupRole role,
        bool isBot = false,
        GroupMemberStatus status = GroupMemberStatus.Active) =>
        new()
        {
            GroupId = groupId,
            NetworkId = networkId,
            Fingerprint = "fp-" + networkId,
            Role = role,
            IsBot = isBot,
            Status = status
        };
}
