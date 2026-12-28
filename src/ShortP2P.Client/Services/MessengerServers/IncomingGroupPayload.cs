namespace ShortP2P.Client.Services.MessengerServers;

/// <summary>One opaque group payload delivered by the messenger server inbox.</summary>
public sealed class IncomingGroupPayload
{
    public required string GroupId { get; init; }

    public required string ServerMessageId { get; init; }

    public required string SenderNetworkId { get; init; }

    public required byte[] Payload { get; init; }

    public required DateTime CreatedUtc { get; init; }
}
