using ShortP2P.Client.Routing;

namespace ShortP2P.Client.Services;

/// <summary>Raised after a GroupInvite (0x34) passes trust, signature, TTL, and blacklist gates.</summary>
public sealed class GroupInviteReceivedEventArgs : EventArgs
{
    public GroupInviteReceivedEventArgs(
        GroupInviteMessage invite,
        string inviterNetworkIdShort,
        string inviterNickname)
    {
        Invite = invite ?? throw new ArgumentNullException(nameof(invite));
        InviterNetworkIdShort = inviterNetworkIdShort ?? "";
        InviterNickname = inviterNickname ?? "";
    }

    public GroupInviteMessage Invite { get; }
    public string InviterNetworkIdShort { get; }
    public string InviterNickname { get; }
}
