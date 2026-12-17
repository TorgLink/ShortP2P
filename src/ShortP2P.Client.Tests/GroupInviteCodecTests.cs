using ShortP2P.Auth.Data;
using ShortP2P.Client.Routing;
using ShortP2P.Crypto;

namespace ShortP2P.Client.Tests;

public class GroupInviteCodecTests
{
    [Fact]
    public void Build_TryParse_round_trip_and_verify()
    {
        var kp = P2PCrypto.GenerateKeyPair();
        var inviter = CompressedNetworkId.FromIdentityPublicKey(kp.PublicKey);
        var target = CompressedNetworkId.New();
        var groupId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        var ts = DateTimeOffset.Parse("2026-06-01T12:00:00Z").ToUnixTimeMilliseconds();

        var wire = GroupInviteCodec.Build(inviter, target, groupId, kp.PrivateKey, ts);
        Assert.Equal(GroupInviteCodec.FrameGroupInvite, wire[0]);
        Assert.True(GroupInviteCodec.TryParse(wire, out var msg));
        Assert.NotNull(msg);
        Assert.Equal(inviter, msg!.InviterNetworkId);
        Assert.Equal(target, msg.TargetNetworkId);
        Assert.Equal(groupId, msg.GroupId);
        Assert.Equal(ts, msg.TimestampUtcMs);
        Assert.Equal(GroupInviteCodec.DefaultTtlSeconds, msg.TtlSeconds);
        Assert.True(GroupInviteCodec.TryVerifySignature(msg, kp.PublicKey));
        Assert.True(GroupInviteCodec.IsWithinValidityWindow(msg,
            DateTimeOffset.FromUnixTimeMilliseconds(ts).AddHours(1)));
    }

    [Fact]
    public void TryParse_rejects_bad_magic()
    {
        var kp = P2PCrypto.GenerateKeyPair();
        var wire = GroupInviteCodec.Build(
            CompressedNetworkId.FromIdentityPublicKey(kp.PublicKey),
            CompressedNetworkId.New(),
            Guid.NewGuid(),
            kp.PrivateKey);
        wire[1] = (byte)'X';
        Assert.False(GroupInviteCodec.TryParse(wire, out _));
    }

    [Fact]
    public void TryParse_rejects_truncated()
    {
        var kp = P2PCrypto.GenerateKeyPair();
        var wire = GroupInviteCodec.Build(
            CompressedNetworkId.FromIdentityPublicKey(kp.PublicKey),
            CompressedNetworkId.New(),
            Guid.NewGuid(),
            kp.PrivateKey);
        Assert.False(GroupInviteCodec.TryParse(wire.AsSpan(0, wire.Length - 5), out _));
    }

    [Fact]
    public void TryParse_rejects_wrong_frame()
    {
        Assert.False(GroupInviteCodec.TryParse(new byte[] { 0x30, 1, 2, 3 }, out _));
    }

    [Fact]
    public void TryVerifySignature_rejects_wrong_key()
    {
        var a = P2PCrypto.GenerateKeyPair();
        var b = P2PCrypto.GenerateKeyPair();
        var wire = GroupInviteCodec.Build(
            CompressedNetworkId.FromIdentityPublicKey(a.PublicKey),
            CompressedNetworkId.New(),
            Guid.NewGuid(),
            a.PrivateKey);
        Assert.True(GroupInviteCodec.TryParse(wire, out var msg));
        Assert.False(GroupInviteCodec.TryVerifySignature(msg!, b.PublicKey));
    }

    [Fact]
    public void IsWithinValidityWindow_rejects_expired()
    {
        var kp = P2PCrypto.GenerateKeyPair();
        var ts = DateTimeOffset.Parse("2026-01-01T00:00:00Z").ToUnixTimeMilliseconds();
        var wire = GroupInviteCodec.Build(
            CompressedNetworkId.FromIdentityPublicKey(kp.PublicKey),
            CompressedNetworkId.New(),
            Guid.NewGuid(),
            kp.PrivateKey,
            ts,
            ttlSeconds: 60);
        Assert.True(GroupInviteCodec.TryParse(wire, out var msg));
        Assert.False(GroupInviteCodec.IsWithinValidityWindow(msg!,
            DateTimeOffset.FromUnixTimeMilliseconds(ts).AddHours(2)));
    }
}
