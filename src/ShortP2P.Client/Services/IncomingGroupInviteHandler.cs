using System.Diagnostics;
using ShortP2P.Auth;
using ShortP2P.Auth.Data;
using ShortP2P.Client.Routing;
using ShortP2P.Crypto;

namespace ShortP2P.Client.Services;

/// <summary>
///     Validates GroupInvite (0x34): known contact trust, Ed25519 signature, TTL, target==self, blacklist.
///     Silent REJECT on any failure (no UI). Does not persist — caller raises / stores.
/// </summary>
public static class IncomingGroupInviteHandler
{
    public static async Task<GroupInviteReceivedEventArgs?> TryValidateAsync(
        ReadOnlyMemory<byte> datagram,
        AuthService auth,
        ChatRepository chats,
        DateTimeOffset? utcNow = null,
        CancellationToken cancellationToken = default)
    {
        if (!GroupInviteCodec.TryParse(datagram.Span, out var invite) || invite == null)
            return null;

        var user = auth.CurrentUser;
        if (user == null)
            return null;

        var myId = CompressedNetworkId.FromShortString(user.NetworkIdShort);
        if (invite.TargetNetworkId != myId)
            return null;

        if (invite.InviterNetworkId == myId)
            return null;

        var now = utcNow ?? DateTimeOffset.UtcNow;
        if (!GroupInviteCodec.IsWithinValidityWindow(invite, now))
        {
            Trace.TraceWarning("[GroupInvite] rejected: outside TTL window");
            return null;
        }

        var inviterShort = invite.InviterNetworkId.ToShortString();
        var blocked = await chats.IsPeerBlockedAsync(user.Id, inviterShort, cancellationToken).ConfigureAwait(false);
        if (blocked)
            return null;

        var chat = await chats.FindChatByPeerNetworkIdAsync(user.Id, inviterShort).ConfigureAwait(false);
        if (chat == null || string.IsNullOrWhiteSpace(chat.PeerRsaPublicJson))
        {
            Trace.TraceWarning("[GroupInvite] rejected: inviter {0} is not a known contact", inviterShort);
            return null;
        }

        if (!IdentityKeySerializer.TryDeserializePublic(chat.PeerRsaPublicJson, out var inviterPub))
            return null;

        if (!GroupInviteCodec.TryVerifySignature(invite, inviterPub))
        {
            Trace.TraceWarning("[GroupInvite] rejected: bad signature from {0}", inviterShort);
            return null;
        }

        var nick = string.IsNullOrWhiteSpace(chat.PeerNickname) ? inviterShort : chat.PeerNickname.Trim();
        return new GroupInviteReceivedEventArgs(invite, inviterShort, nick);
    }
}
