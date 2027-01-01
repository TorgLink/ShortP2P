namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>Either participant proposes a new symmetric target bitrate.</summary>
public sealed class CallRateChangeRequest
{
    public required string CallId { get; init; }
    public required int Generation { get; init; }
    public required int BitrateKbps { get; init; }
}
