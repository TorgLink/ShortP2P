using ShortP2P.MessengerServer.Contracts.Dtos;
using ShortP2P.MessengerServer.UseCases.Abstractions;

namespace ShortP2P.MessengerServer.UseCases.Groups;

public sealed class GetGroupAdmissionUseCase(IGroupAdmissionStore store)
{
    public Task<GroupAdmissionDto?> ExecuteAsync(
        string groupId,
        string networkId,
        CancellationToken cancellationToken = default) =>
        store.GetAdmissionAsync(groupId, networkId, cancellationToken);
}
