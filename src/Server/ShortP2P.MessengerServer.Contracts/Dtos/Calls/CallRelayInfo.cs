namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>UDP relay endpoint and call-scoped token for one participant.</summary>
public sealed class CallRelayInfo
{
    public required string Host { get; init; }
    public required int Port { get; init; }
    public required string TokenHex { get; init; }
    public required int Slot { get; init; }
}
