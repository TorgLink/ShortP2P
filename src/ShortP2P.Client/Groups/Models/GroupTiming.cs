namespace ShortP2P.Client.Groups.Models;

/// <summary>
/// Shared time windows from TLP-1 (§2 #34 ping activity for quorum N; CR open window).
/// </summary>
public static class GroupTiming
{
    /// <summary>Ping activity window and CR open timeout: 24 hours.</summary>
    public const int ActivityAndCrTimeoutHours = 24;

    public static readonly TimeSpan ActivityAndCrTimeout =
        TimeSpan.FromHours(ActivityAndCrTimeoutHours);
}
