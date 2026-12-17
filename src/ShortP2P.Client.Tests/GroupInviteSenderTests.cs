using System.Net;
using ShortP2P.Auth.Data;
using ShortP2P.Client.Data;
using ShortP2P.Client.Routing;
using ShortP2P.Client.Services;
using ShortP2P.Crypto;
using ShortP2P.Transport;

namespace ShortP2P.Client.Tests;

public class GroupInviteSenderTests
{
    [Fact]
    public async Task TrySendToChatAsync_returns_false_when_peer_has_no_ip()
    {
        var kp = P2PCrypto.GenerateKeyPair();
        var inviter = CompressedNetworkId.FromIdentityPublicKey(kp.PublicKey);
        var target = CompressedNetworkId.New();
        var frame = GroupInviteCodec.Build(inviter, target, Guid.NewGuid(), kp.PrivateKey);
        var chat = new ChatEntity
        {
            PeerHost = target.ToShortString(), // NetworkId only — not a UDP IP
            PeerNetworkIdShort = target.ToShortString(),
            PeerRsaPublicJson = IdentityKeySerializer.SerializePublic(kp.PublicKey)
        };

        var ok = await GroupInviteSender.TrySendToChatAsync(chat, frame, new NeverAcquireUdpFactory())
            .ConfigureAwait(false);

        Assert.False(ok);
    }

    [Fact]
    public async Task SendToChatAsync_throws_when_peer_has_no_ip()
    {
        var kp = P2PCrypto.GenerateKeyPair();
        var inviter = CompressedNetworkId.FromIdentityPublicKey(kp.PublicKey);
        var target = CompressedNetworkId.New();
        var frame = GroupInviteCodec.Build(inviter, target, Guid.NewGuid(), kp.PrivateKey);
        var chat = new ChatEntity
        {
            PeerHost = "aa:bb:cc:dd:ee:ff", // Bluetooth MAC only
            PeerNetworkIdShort = target.ToShortString()
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                GroupInviteSender.SendToChatAsync(chat, frame, new NeverAcquireUdpFactory()))
            .ConfigureAwait(false);

        Assert.Contains("usable invite address", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FrameGroupInvite_is_distinct_from_chat_wire_framed_prefix()
    {
        // Server demux keys off byte0 == 0x34 before ChatWire ingest (magic S2P1).
        Assert.Equal(0x34, GroupInviteCodec.FrameGroupInvite);
        Assert.NotEqual((byte)'S', GroupInviteCodec.FrameGroupInvite);
    }

    /// <summary>Acquire must not run when soft-fail skips UDP.</summary>
    private sealed class NeverAcquireUdpFactory : IUdpTransportFactory
    {
        public UdpTransport Acquire(IPAddress ip, int port, bool enableBroadcast = false) =>
            throw new InvalidOperationException("Acquire must not be called when peer has no IP.");

        public ValueTask ReleaseAsync(UdpTransport transport, CancellationToken cancellationToken = default) =>
            default;
    }
}
