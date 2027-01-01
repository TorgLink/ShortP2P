namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>Callee rejects a pending call.</summary>
public sealed class CallRejectRequest
{
    public required string CallId { get; init; }
    public string? Reason { get; init; }
}
