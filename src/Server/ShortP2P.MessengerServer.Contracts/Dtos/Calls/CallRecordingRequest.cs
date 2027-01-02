namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>Starts or stops recording for the current call participant.</summary>
public sealed class CallRecordingRequest
{
    public required string CallId { get; init; }
    public bool Enabled { get; init; }
}
