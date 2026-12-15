namespace ShortP2P.Client.Groups.Transport;

/// <summary>
/// Thin transport view of a member for fan-out / catch-up.
/// TODO(data-layer): replace with Actual State Membership types when TRL data agent lands (TRL-72 leaves).
/// </summary>
public sealed record GroupMemberTransportSnapshot(
    string NetworkIdShort,
    GroupMemberTransportStatus Status,
    bool IsBot,
    bool ServerReachable,
    bool HasUdpEndpoint,
    bool HasBluetoothEndpoint,
    /// <summary>Known Meshtastic/LoRa unicast address; null = no mesh unicast (§2 #53).</summary>
    string? MeshId);

/// <summary>Transport-facing membership status. Full schema owned by data layer.</summary>
public enum GroupMemberTransportStatus : byte
{
    Active = 0,
    Banned = 1,
    PendingJoin = 2,
    Left = 3
}
