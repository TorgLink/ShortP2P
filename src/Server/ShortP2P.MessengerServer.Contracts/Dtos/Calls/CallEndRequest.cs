namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>Either participant ends the call.</summary>
public sealed class CallEndRequest
{
    public required string CallId { get; init; }
}
