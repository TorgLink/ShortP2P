namespace ShortP2P.Client.Groups.Transport;

/// <summary>
/// TRL-75: catch-up order Server → UDP → Bluetooth → LoRa for Actual State (§2 #21)
/// and for Ephemeral feed when server is available (§2 #40), even if sender path is manual Mesh.
/// Feed class and outbound path are intentionally not inputs: inbound catch-up must not reorder
/// when the sender uses Mesh (§2 #40).
/// </summary>
public static class GroupCatchUpOrder
{
    public static IReadOnlyList<GroupTransportChannel> Channels { get; } =
    [
        GroupTransportChannel.Server,
        GroupTransportChannel.Udp,
        GroupTransportChannel.Bluetooth,
        GroupTransportChannel.LoRa
    ];

    /// <summary>
    /// Inbound catch-up never skips Server when it is available.
    /// Manual Mesh outbound path and retention class do not change this order (§2 #40).
    /// </summary>
    public static IReadOnlyList<GroupTransportChannel> ForInbound(bool serverAvailable)
    {
        if (serverAvailable)
            return Channels;

        // No server: start at UDP
        return Channels.Where(c => c != GroupTransportChannel.Server).ToArray();
    }

    /// <summary>
    /// Sequential poll helper: try next channel only when upper did not satisfy the request.
    /// Parallel poll of all channels is not the default (§13.5a).
    /// </summary>
    public static GroupTransportChannel? NextAfter(
        GroupTransportChannel current,
        IReadOnlyList<GroupTransportChannel> order)
    {
        var idx = -1;
        for (var i = 0; i < order.Count; i++)
        {
            if (order[i] == current)
            {
                idx = i;
                break;
            }
        }

        if (idx < 0 || idx + 1 >= order.Count)
            return null;
        return order[idx + 1];
    }
}
