using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Persistence;
using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Engine;

/// <summary>
/// Quorum threshold from denominator N: Active human NetworkIds with at least one accepted ping
/// in the last 24 hours, excluding the initiator and bots.
/// Threshold by N:
/// <list type="bullet">
/// <item><description>N = 0 → auto-confirm (0 approvals required)</description></item>
/// <item><description>N = 1 or 2 → 100% (N approvals required)</description></item>
/// <item><description>N = 3..7 inclusive → simple majority floor(N/2)+1</description></item>
/// <item><description>N ≥ 8 → floor(N × 0.75)</description></item>
/// </list>
/// A timely vote from an Active human who is not in N still counts toward the threshold.
/// </summary>
public static class GroupQuorum
{
    /// <summary>§2 #34: Active humans must have an accepted ping within this window.</summary>
    public static readonly TimeSpan ActivityWindow = GroupTiming.ActivityAndCrTimeout;

    /// <summary>N = 1..UnanimousMaxN require all N approvals.</summary>
    public const int UnanimousMaxN = 2;

    /// <summary>N = (UnanimousMaxN+1)..SimpleMajorityMaxN use floor(N/2)+1.</summary>
    public const int SimpleMajorityMaxN = 7;

    /// <summary>N ≥ SimpleMajorityMaxN+1 use floor(N × ThreeQuartersFraction).</summary>
    public const double ThreeQuartersFraction = 3.0 / 4.0;

    public static int RequiredApprovals(int n)
    {
        if (n <= 0)
            return 0;
        if (n <= UnanimousMaxN)
            return n;
        // 3..7: simple majority
        if (n <= SimpleMajorityMaxN)
            return (n / 2) + 1;
        // 8+: three-quarters (floor)
        return (int)Math.Floor(n * ThreeQuartersFraction);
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
