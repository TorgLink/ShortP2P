namespace ShortP2P.Client.Data;

/// <summary>Where a group CR outbox row should be delivered.</summary>
public static class GroupCrOutboxTargetKind
{
    public const string MessengerServer = "MessengerServer";
    public const string UdpPeer = "UdpPeer";
    public const string Bluetooth = "Bluetooth";
    public const string LoRa = "LoRa";
}
