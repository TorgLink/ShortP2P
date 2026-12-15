using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Persistence;
using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Engine;

/// <summary>
/// Quorum rules (§5): N = human Active NetworkIds with ≥1 accepted ping in last 24h, excluding initiator and bots.
/// N=0 → auto; N=1|2 → 100%; N≥3 → floor(N×0.75). Votes from non-N members still count if timely.
/// </summary>
public static class GroupQuorum
{
    public static readonly TimeSpan ActivityWindow = TimeSpan.FromHours(24);

    public static int RequiredApprovals(int n)
    {
        if (n <= 0)
            return 0;
        if (n <= 2)
            return n;
        return (int)Math.Floor(n * 0.75);
    }

    /// <summary>
    /// Builds denominator N: Active humans with recent ping, excluding initiator and bots.
    /// </summary>
    public static IReadOnlyList<string> BuildDenominator(
        GroupActualState state,
        string initiatorNetworkId,
        IReadOnlySet<string> recentlyPingedNetworkIds)
    {
        Require.NotNull(state);
        Require.NotNull(recentlyPingedNetworkIds);
        var initiator = GroupIds.Canonical(initiatorNetworkId);
        var result = new List<string>();
        foreach (var m in state.Members)
        {
            if (m.IsBot)
                continue;
            if (m.Status != GroupMemberStatus.Active)
                continue;
            var nid = GroupIds.Canonical(m.NetworkId);
            if (nid.Length == 0)
                continue;
            if (GroupIds.Equal(nid, initiator))
                continue;
            if (!recentlyPingedNetworkIds.Contains(nid) &&
                !recentlyPingedNetworkIds.Any(p => GroupIds.Equal(p, nid)))
                continue;
            result.Add(nid);
        }

        return result;
    }

    public static bool HasQuorum(
        GroupActualState state,
        GroupChangeRequest request,
        IReadOnlySet<string> recentlyPingedNetworkIds,
        out int n,
        out int required,
        out int approvingVotes)
    {
        Require.NotNull(state);
        Require.NotNull(request);
        var denominator = BuildDenominator(state, request.InitiatorNetworkId, recentlyPingedNetworkIds);
        n = denominator.Count;
        required = RequiredApprovals(n);
        approvingVotes = CountValidVotes(state, request);
        return approvingVotes >= required;
    }

    /// <summary>
    /// Votes from Banned / Left / bots do not count. Initiator does not vote (not in N).
    /// A vote from an Active human not in N still counts toward the threshold.
    /// </summary>
    public static int CountValidVotes(GroupActualState state, GroupChangeRequest request)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var count = 0;
        foreach (var vote in request.Votes)
        {
            var voter = GroupIds.Canonical(vote.VoterNetworkId);
            if (voter.Length == 0 || !seen.Add(voter))
                continue;
            if (GroupIds.Equal(voter, request.InitiatorNetworkId))
                continue;
            var member = state.FindMember(voter) ??
                         state.Members.FirstOrDefault(m => GroupIds.Equal(m.NetworkId, voter));
            if (member == null)
                continue;
            if (member.IsBot)
                continue;
            if (member.Status != GroupMemberStatus.Active)
                continue;
            count++;
        }

        return count;
    }
}
