namespace ShortP2P.MessengerServer.Contracts.Dtos;

public sealed class GroupQuorumStatusDto
{
    public required string GroupId { get; init; }
    public required string CrId { get; init; }
    public required string TargetNetworkId { get; init; }
    public required int EligibleVoters { get; init; }
    public required int RequiredApprovals { get; init; }
    public required int ApproveVotes { get; init; }
    public required bool QuorumMet { get; init; }
    public required bool Expired { get; init; }
    public GroupAdmissionStatusDto? TargetAdmission { get; init; }
}
