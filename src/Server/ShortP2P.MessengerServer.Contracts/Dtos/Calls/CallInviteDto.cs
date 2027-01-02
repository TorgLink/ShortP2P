namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>Pending invite listed for the callee.</summary>
public sealed class CallInviteDto
{
    public required string CallId { get; init; }
    public required string CallerNetworkId { get; init; }
    public CallMode Mode { get; init; }
    public CallRatePolicy RatePolicy { get; init; }
    public int BitrateKbps { get; init; }
    public int FrameMs { get; init; }
    public bool Recording { get; init; }
    public required DateTime CreatedAtUtc { get; init; }
}
