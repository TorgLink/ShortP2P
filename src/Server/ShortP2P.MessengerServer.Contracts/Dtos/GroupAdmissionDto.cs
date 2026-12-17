namespace ShortP2P.MessengerServer.Contracts.Dtos;

public sealed class GroupAdmissionDto
{
    public required string GroupId { get; init; }
    public required string NetworkId { get; init; }
    public required GroupAdmissionStatusDto Status { get; init; }
    public string? Role { get; init; }
}
