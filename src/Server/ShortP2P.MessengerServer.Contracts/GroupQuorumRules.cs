namespace ShortP2P.MessengerServer.Contracts;

/// <summary>
/// TLP-1 §5 quorum thresholds. N = ping-active humans excluding the CR initiator (no bots).
/// </summary>
public static class GroupQuorumRules
{
    public static readonly TimeSpan OpenCrTimeout = TimeSpan.FromHours(24);

    /// <summary>Required Approve votes from eligible voters (excluding initiator).</summary>
    public static int RequiredApprovals(int eligibleVotersExcludingInitiator)
    {
        var n = eligibleVotersExcludingInitiator;
        if (n < 0)
            n = 0;
        if (n == 0)
            return 0;
        if (n is 1 or 2)
            return n;
        if (n <= 7)
            return (n / 2) + 1;
        return (int)Math.Floor(n * 0.75);
    }

    public static bool IsQuorumMet(int eligibleVotersExcludingInitiator, int approveVotes) =>
        approveVotes >= RequiredApprovals(eligibleVotersExcludingInitiator);
}
