using System.Net;
using ShortP2P.Auth;
using ShortP2P.Auth.Data;
using ShortP2P.Client.Data;
using ShortP2P.Client.Routing;
using ShortP2P.Transport;
using ShortP2P.Transport.Abstractions;

namespace ShortP2P.Client.Services;

/// <summary>Sends a GroupInvite (0x34) frame to a known contact over the UDP invite port.</summary>
public static class GroupInviteSender
{
    public static async Task SendToChatAsync(
        ChatEntity peerChat,
        byte[] frame,
        IUdpTransportFactory udpFactory,
        Func<TransportAddress, ITransport?>? resolveOutboundTransport = null,
        CancellationToken cancellationToken = default)
    {
        Require.NotNull(peerChat);
        Require.NotNull(frame);
        Require.NotNull(udpFactory);
        if (frame.Length == 0 || frame[0] != GroupInviteCodec.FrameGroupInvite)
            throw new ArgumentException("Expected GroupInvite frame.", nameof(frame));

        var dest = TryResolvePeerInviteAddress(peerChat);
        if (dest != null && resolveOutboundTransport != null)
        {
            var hostTransport = resolveOutboundTransport(dest);
            if (hostTransport != null)
            {
                await hostTransport.SendAsync(frame, dest, cancellationToken).ConfigureAwait(false);
                return;
            }
        }

        var host = PeerHostList.PrimaryHost(peerChat.PeerHost);
        if (string.IsNullOrWhiteSpace(host) || !IPAddress.TryParse(host.Trim(), out var ip))
            throw new InvalidOperationException("Peer has no usable invite address.");

        var ep = new IPEndPoint(ip, GroupInviteCodec.InviteUdpPort);
        var destUdp = UdpTransportAddress.FromIPEndPoint(ep);
        var udp = udpFactory.Acquire(IPAddress.Any, GroupInviteCodec.InviteUdpPort);
        try
        {
            await udp.StartAsync(cancellationToken).ConfigureAwait(false);
            await udp.SendAsync(frame, destUdp, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            try
            {
                await udpFactory.ReleaseAsync(udp, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // ignore
            }
        }
    }

    public static byte[] BuildFrame(
        AuthService auth,
        Guid groupId,
        CompressedNetworkId targetNetworkId,
        uint ttlSeconds = GroupInviteCodec.DefaultTtlSeconds)
    {
        Require.NotNull(auth);
        var user = auth.CurrentUser ?? throw new InvalidOperationException("Not signed in.");
        var inviter = CompressedNetworkId.FromShortString(user.NetworkIdShort);
        return GroupInviteCodec.Build(
            inviter,
            targetNetworkId,
            groupId,
            auth.GetCurrentPrivateKey(),
            ttlSeconds: ttlSeconds);
    }

    private static TransportAddress? TryResolvePeerInviteAddress(ChatEntity peerChat)
    {
        var host = PeerHostList.PrimaryHost(peerChat.PeerHost);
        if (string.IsNullOrWhiteSpace(host))
            return null;
        if (IPAddress.TryParse(host.Trim(), out var ip))
            return UdpTransportAddress.FromIPEndPoint(new IPEndPoint(ip, GroupInviteCodec.InviteUdpPort));
        return null;
    }
}
