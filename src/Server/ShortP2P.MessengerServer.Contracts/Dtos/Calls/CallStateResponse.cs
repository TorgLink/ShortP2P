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
    /// <summary>True when the viewer's own side is recording this call.</summary>
    public bool RecordingByMe { get; init; }
    /// <summary>True when the other participant is recording this call.</summary>
    public bool RecordingByPeer { get; init; }
    public string? Reason { get; init; }
    public required DateTime UpdatedAtUtc { get; init; }
}
