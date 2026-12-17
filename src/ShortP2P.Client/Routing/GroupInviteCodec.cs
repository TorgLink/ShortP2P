using System.Buffers.Binary;
using ShortP2P.Auth.Data;
using ShortP2P.Crypto;

namespace ShortP2P.Client.Routing;

/// <summary>
///     Group invite frame (0x34): owner/admin invites a known contact into a group.
///     No public key or group secrets on the wire — trust comes from an existing contact.
/// </summary>
public static class GroupInviteCodec
{
    public const byte FrameGroupInvite = 0x34;

    /// <summary>Same UDP port as <see cref="ChatInviteCodec.InviteUdpPort"/> for 1:1 invite delivery.</summary>
    public const int InviteUdpPort = ChatInviteCodec.InviteUdpPort;

    public const uint DefaultTtlSeconds = 172800; // 48 hours

    /// <summary>Allowed clock skew when checking TimestampUTC (matches CR anti-replay ±5 min).</summary>
    public const int TimestampSkewSeconds = 5 * 60;

    private const byte WireVersion = 1;

    private static ReadOnlySpan<byte> Magic => "SP2G"u8;

    /// <summary>
    ///     Fixed header length after the frame byte, before the signature length field:
    ///     Magic(4) + Version(1) + Inviter(12) + Target(12) + GroupId(16) + Timestamp(8) + Ttl(4).
    /// </summary>
    public const int SignedBodyLength = 4 + 1 + CompressedNetworkId.WireLength * 2 + 16 + 8 + 4;

    public static byte[] Build(
        CompressedNetworkId inviterNetworkId,
        CompressedNetworkId targetNetworkId,
        Guid groupId,
        IdentityPrivateKey inviterPrivateKey,
        long? timestampUtcMs = null,
        uint ttlSeconds = DefaultTtlSeconds)
    {
        Require.NotNull(inviterPrivateKey);
        if (groupId == Guid.Empty)
            throw new ArgumentException("GroupId must be non-empty.", nameof(groupId));
        if (ttlSeconds == 0)
            throw new ArgumentOutOfRangeException(nameof(ttlSeconds));

        var ts = timestampUtcMs ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var signedBody = WriteSignedBody(inviterNetworkId, targetNetworkId, groupId, ts, ttlSeconds);
        var signature = IdentitySign.Sign(inviterPrivateKey, signedBody);

        var buf = new byte[1 + SignedBodyLength + 2 + signature.Length];
        buf[0] = FrameGroupInvite;
        signedBody.CopyTo(buf.AsSpan(1));
        var o = 1 + SignedBodyLength;
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(o, 2), (ushort)signature.Length);
        o += 2;
        signature.CopyTo(buf.AsSpan(o));
        return buf;
    }

    public static bool TryParse(ReadOnlySpan<byte> datagram, out GroupInviteMessage? message)
    {
        message = null;
        if (datagram.Length < 1 + SignedBodyLength + 2 || datagram[0] != FrameGroupInvite)
            return false;

        var body = datagram.Slice(1);
        if (!body.StartsWith(Magic) || body[4] != WireVersion)
            return false;

        var o = 5;
        var inviter = CompressedNetworkId.FromWireBytes(body.Slice(o, CompressedNetworkId.WireLength));
        o += CompressedNetworkId.WireLength;
        var target = CompressedNetworkId.FromWireBytes(body.Slice(o, CompressedNetworkId.WireLength));
        o += CompressedNetworkId.WireLength;
        var groupId = new Guid(body.Slice(o, 16).ToArray());
        o += 16;
        var timestampUtcMs = BinaryPrimitives.ReadInt64BigEndian(body.Slice(o, 8));
        o += 8;
        var ttlSeconds = BinaryPrimitives.ReadUInt32BigEndian(body.Slice(o, 4));
        o += 4;

        if (o != SignedBodyLength || ttlSeconds == 0 || groupId == Guid.Empty)
            return false;
        if (body.Length < o + 2)
            return false;

        var sigLen = BinaryPrimitives.ReadUInt16BigEndian(body.Slice(o, 2));
        o += 2;
        if (sigLen == 0 || body.Length != o + sigLen)
            return false;

        var signedBody = body.Slice(0, SignedBodyLength).ToArray();
        var signature = body.Slice(o, sigLen).ToArray();
        message = new GroupInviteMessage(inviter, target, groupId, timestampUtcMs, ttlSeconds, signature,
            signedBody);
        return true;
    }

    public static bool IsWithinValidityWindow(GroupInviteMessage message, DateTimeOffset utcNow)
    {
        Require.NotNull(message);
        var skew = TimeSpan.FromSeconds(TimestampSkewSeconds);
        if (message.TimestampUtc > utcNow + skew)
            return false;
        return utcNow <= message.ExpiresUtc + skew;
    }

    public static bool TryVerifySignature(GroupInviteMessage message, IdentityPublicKey inviterPublicKey)
    {
        Require.NotNull(message);
        Require.NotNull(inviterPublicKey);
        if (!message.InviterNetworkId.MatchesIdentityPublicKey(inviterPublicKey))
            return false;
        return IdentitySign.Verify(inviterPublicKey, message.SignedBody.Span, message.Signature.Span);
    }

    private static byte[] WriteSignedBody(
        CompressedNetworkId inviterNetworkId,
        CompressedNetworkId targetNetworkId,
        Guid groupId,
        long timestampUtcMs,
        uint ttlSeconds)
    {
        var buf = new byte[SignedBodyLength];
        var o = 0;
        Magic.CopyTo(buf.AsSpan(o, 4));
        o += 4;
        buf[o++] = WireVersion;
        if (!inviterNetworkId.TryWriteBytes(buf.AsSpan(o, CompressedNetworkId.WireLength)))
            throw new InvalidOperationException("Failed to write inviter network id.");
        o += CompressedNetworkId.WireLength;
        if (!targetNetworkId.TryWriteBytes(buf.AsSpan(o, CompressedNetworkId.WireLength)))
            throw new InvalidOperationException("Failed to write target network id.");
        o += CompressedNetworkId.WireLength;
        var groupBytes = groupId.ToByteArray();
        groupBytes.CopyTo(buf.AsSpan(o, 16));
        o += 16;
        BinaryPrimitives.WriteInt64BigEndian(buf.AsSpan(o, 8), timestampUtcMs);
        o += 8;
        BinaryPrimitives.WriteUInt32BigEndian(buf.AsSpan(o, 4), ttlSeconds);
        return buf;
    }
}
