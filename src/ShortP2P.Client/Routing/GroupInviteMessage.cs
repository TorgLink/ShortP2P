using ShortP2P.Auth.Data;

namespace ShortP2P.Client.Routing;

/// <summary>Parsed GroupInvite frame (0x34) without transport metadata.</summary>
public sealed class GroupInviteMessage(
    CompressedNetworkId inviterNetworkId,
    CompressedNetworkId targetNetworkId,
    Guid groupId,
    long timestampUtcMs,
    uint ttlSeconds,
    ReadOnlyMemory<byte> signature,
    ReadOnlyMemory<byte> signedBody)
{
    public CompressedNetworkId InviterNetworkId { get; } = inviterNetworkId;
    public CompressedNetworkId TargetNetworkId { get; } = targetNetworkId;
    public Guid GroupId { get; } = groupId;
    public long TimestampUtcMs { get; } = timestampUtcMs;
    public uint TtlSeconds { get; } = ttlSeconds;
    public ReadOnlyMemory<byte> Signature { get; } = signature;

    /// <summary>Canonical bytes covered by <see cref="Signature"/> (Magic..TtlSeconds).</summary>
    public ReadOnlyMemory<byte> SignedBody { get; } = signedBody;

    public DateTimeOffset TimestampUtc =>
        DateTimeOffset.FromUnixTimeMilliseconds(TimestampUtcMs);

    public DateTimeOffset ExpiresUtc =>
        TimestampUtc.AddSeconds(TtlSeconds);
}
