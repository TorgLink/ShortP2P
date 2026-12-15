using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Models;

public sealed class GroupChangeRequest
{
    public required Guid ChangeRequestId { get; init; }
    public required Guid GroupId { get; init; }
    public required GroupChangeType ChangeType { get; init; }
    public required string InitiatorNetworkId { get; init; }
    public string InitiatorFingerprint { get; set; } = "";
    public required GroupChangeData ChangeData { get; init; }
    public required DateTime CreateUtc { get; init; }
    public GroupChangeRequestStatus Status { get; set; } = GroupChangeRequestStatus.Open;
    public IList<GroupChangeVote> Votes { get; set; } = new List<GroupChangeVote>();
}

public sealed class GroupChangeVote
{
    public required Guid ChangeRequestId { get; init; }
    public required string VoterNetworkId { get; init; }
    public string VoterFingerprint { get; set; } = "";
    public required DateTime VotedUtc { get; init; }
    /// <summary>Opaque signature bytes over the CR ballot (storage only at DAL).</summary>
    public byte[]? Signature { get; set; }
}
