namespace ShortP2P.Client.Groups.Wire;

/// <summary>BanReason wire limits (§2 #51–52).</summary>
public static class BanReasonLimits
{
    /// <summary>New bans require codes 1..MaxInclusive; 0 is legacy/absent only.</summary>
    public const byte MaxInclusive = (byte)BanReasonCode.Other;

    /// <summary>Optional free-text comment clipped to this length (§2 #52).</summary>
    public const int CommentMaxLength = 30;
}
