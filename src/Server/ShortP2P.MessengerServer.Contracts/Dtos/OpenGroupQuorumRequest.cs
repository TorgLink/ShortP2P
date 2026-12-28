namespace ShortP2P.MessengerServer.Contracts.Dtos;

/// <summary>
/// Opens a group CR quorum session on the server.
/// Eligible voters are the ping-active humans at initiate time (excluding initiator).
/// </summary>
public sealed class OpenGroupQuorumRequest
{
    public required string GroupId { get; init; }
    public required string CrId { get; init; }
    public required string InitiatorNetworkId { get; init; }
    /// <summary>ApproveMember target; null for a DeleteMessage CR.</summary>
    public string? TargetNetworkId { get; init; }
    /// <summary>CR type: ApproveMember (default) or DeleteMessage.</summary>
    public string ChangeType { get; init; } = "ApproveMember";
    /// <summary>Ping-active human NetworkIds excluding the initiator.</summary>
    public required string[] EligibleVoterNetworkIds { get; init; }
    public DateTime CreatedUtc { get; init; }
}
