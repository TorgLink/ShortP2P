namespace ShortP2P.Client.Groups.Transport;

public enum GroupChannelVerdict : byte
{
    May = 0,
    Prefer = 1,
    MustNot = 2
}

public readonly record struct GroupChannelDecision(
    GroupChannelVerdict Verdict,
    string? Reason)
{
    public bool IsAllowed => Verdict is GroupChannelVerdict.May or GroupChannelVerdict.Prefer;

    public static GroupChannelDecision May() => new(GroupChannelVerdict.May, null);

    public static GroupChannelDecision Prefer(string? reason = null) =>
        new(GroupChannelVerdict.Prefer, reason);

    public static GroupChannelDecision MustNot(string reason) =>
        new(GroupChannelVerdict.MustNot, reason);
}
