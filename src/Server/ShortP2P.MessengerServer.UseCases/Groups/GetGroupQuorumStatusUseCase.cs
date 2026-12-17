using ShortP2P.MessengerServer.Contracts.Dtos;
using ShortP2P.MessengerServer.UseCases.Abstractions;

namespace ShortP2P.MessengerServer.UseCases.Groups;

public sealed class GetGroupQuorumStatusUseCase(IGroupAdmissionStore store)
{
    public Task<GroupQuorumStatusDto?> ExecuteAsync(
        string groupId,
        string crId,
        CancellationToken cancellationToken = default) =>
        store.GetQuorumStatusAsync(groupId, crId, cancellationToken);
}
