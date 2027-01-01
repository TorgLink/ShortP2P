namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>Aggregate relay-capacity snapshot used by callers choosing a server.</summary>
public sealed class ServerRelayCapacityResponse
{
    public required int MaxRelaysInSettings { get; init; }
    public required int MaxRelaysByThroughput { get; init; }
    public required int MaxRelays { get; init; }
    public required int ReservedRelays { get; init; }
    public required int FreeRelays { get; init; }
    public required int MaxIngressKbps { get; init; }
    public required int MaxEgressKbps { get; init; }
    public required int MaxIngressPps { get; init; }
    public required int MaxEgressPps { get; init; }
    public required DateTime MeasuredAtUtc { get; init; }
    public required DateTime ExpiresAtUtc { get; init; }
}
