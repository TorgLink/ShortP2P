namespace ShortP2P.MessengerServer.Contracts.Dtos;

/// <summary>
/// Opens an ApproveMember quorum session on the server.
/// Eligible voters are the ping-active humans at initiate time (excluding initiator).
/// </summary>
public sealed class OpenGroupQuorumRequest
{
    public required string GroupId { get; init; }
    public required string CrId { get; init; }
    public required string InitiatorNetworkId { get; init; }
    public required string TargetNetworkId { get; init; }
    /// <summary>Ping-active human NetworkIds excluding the initiator.</summary>
    public required string[] EligibleVoterNetworkIds { get; init; }
    public DateTime CreatedUtc { get; init; }
}
