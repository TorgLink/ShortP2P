namespace ShortP2P.Client.Groups.Transport;

/// <summary>TRL-73 / §2 #38: one logical put + multi-target NetworkId list for server path.</summary>
public sealed record GroupServerMultiTargetPut(
    IReadOnlyList<string> TargetNetworkIds,
    GroupRetentionClass RetentionClass);

/// <summary>§2 #53: mesh delivery is unicast to a known MeshId only — never radio-broadcast.</summary>
public sealed record GroupMeshUnicast(
    string NetworkIdShort,
    string MeshId);

public sealed record GroupDirectPeerSend(
    string NetworkIdShort,
    GroupTransportChannel Channel);

public sealed record GroupFanOutRejection(
    string NetworkIdShort,
    string Reason);

/// <summary>Result of <see cref="GroupFanOutPlanner"/> for one logical MSG/CR/TECH id.</summary>
public sealed class GroupFanOutPlan
{
    public required Guid LogicalPayloadId { get; init; }
    public required GroupPayloadKind Kind { get; init; }
    public required GroupRetentionClass RetentionClass { get; init; }

    /// <summary>§2 #38: single server put with expand list; null if no server targets.</summary>
    public GroupServerMultiTargetPut? ServerPut { get; init; }

    public IReadOnlyList<GroupDirectPeerSend> UdpSends { get; init; } = [];
    public IReadOnlyList<GroupDirectPeerSend> BluetoothSends { get; init; } = [];
    public IReadOnlyList<GroupMeshUnicast> MeshUnicasts { get; init; } = [];
    public IReadOnlyList<GroupFanOutRejection> Rejected { get; init; } = [];

    /// <summary>Members that should get attachment stub instead of full body on their path.</summary>
    public IReadOnlyList<string> StubInsteadOfBodyNetworkIds { get; init; } = [];

    public bool HasAnyDelivery =>
        ServerPut is { TargetNetworkIds.Count: > 0 }
        || UdpSends.Count > 0
        || BluetoothSends.Count > 0
        || MeshUnicasts.Count > 0;
}
