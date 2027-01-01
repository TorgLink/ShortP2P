namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>Callee accepts a pending call on the same server.</summary>
public sealed class CallAcceptRequest
{
    public required string CallId { get; init; }
}
