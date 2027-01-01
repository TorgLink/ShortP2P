namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>Current call state returned by call-signaling operations.</summary>
public sealed class CallStateResponse
{
    public required string CallId { get; init; }
    public required CallMode Mode { get; init; }
    public required CallState State { get; init; }
    public required string CallerNetworkId { get; init; }
    public required string CalleeNetworkId { get; init; }
    public required CallRatePolicy RatePolicy { get; init; }
    public required int BitrateKbps { get; init; }
    public required int FrameMs { get; init; }
    public required int Generation { get; init; }
    public CallRelayInfo? Relay { get; init; }
    public string? Reason { get; init; }
    public required DateTime UpdatedAtUtc { get; init; }
}
