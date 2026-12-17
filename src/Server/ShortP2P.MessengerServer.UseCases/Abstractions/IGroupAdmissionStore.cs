using ShortP2P.MessengerServer.Contracts.Dtos;

namespace ShortP2P.MessengerServer.UseCases.Abstractions;

public interface IGroupAdmissionStore
{
    Task UpsertAdmissionAsync(
        string groupId,
        string networkId,
        GroupAdmissionStatusDto status,
        string? role,
        CancellationToken cancellationToken = default);

    Task<GroupAdmissionDto?> GetAdmissionAsync(
        string groupId,
        string networkId,
        CancellationToken cancellationToken = default);

    Task OpenQuorumAsync(
        OpenGroupQuorumRequest request,
        CancellationToken cancellationToken = default);

    Task<GroupQuorumStatusDto> SubmitVoteAsync(
        SubmitGroupVoteRequest request,
        CancellationToken cancellationToken = default);

    Task<GroupQuorumStatusDto?> GetQuorumStatusAsync(
        string groupId,
        string crId,
        CancellationToken cancellationToken = default);
}
