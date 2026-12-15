namespace ShortP2P.Client.Groups.Transport;

/// <summary>
/// Catch-up / fan-out channels. Order for inbound catch-up is fixed: Server → Udp → Bluetooth → LoRa (§2 #21/#40).
/// </summary>
public enum GroupTransportChannel : byte
{
    Server = 0,
    Udp = 1,
    Bluetooth = 2,
    /// <summary>Meshtastic / LoRa — unicast to known MeshId only (§2 #53).</summary>
    LoRa = 3
}
