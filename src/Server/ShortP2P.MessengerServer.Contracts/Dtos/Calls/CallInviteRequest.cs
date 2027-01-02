namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>Caller-side invite for the server-relay prototype.</summary>
public sealed class CallInviteRequest
{
    public required string CallId { get; init; }
    public required string TargetNetworkId { get; init; }
    public CallMode Mode { get; init; } = CallMode.Server;
    public CallRatePolicy RatePolicy { get; init; } = CallRatePolicy.Dynamic;
    public int BitrateKbps { get; init; } = 8;
    public int FrameMs { get; init; } = 60;

    /// <summary>True when the caller wants to record the call from the start.</summary>
    public bool Recording { get; init; }
}
