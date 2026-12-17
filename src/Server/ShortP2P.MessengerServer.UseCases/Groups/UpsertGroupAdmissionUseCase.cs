using ShortP2P.MessengerServer.Contracts.Dtos;
using ShortP2P.MessengerServer.UseCases.Abstractions;

namespace ShortP2P.MessengerServer.UseCases.Groups;

public sealed class UpsertGroupAdmissionUseCase(IGroupAdmissionStore store)
{
    public Task ExecuteAsync(UpsertGroupAdmissionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return store.UpsertAdmissionAsync(
            request.GroupId,
            request.NetworkId,
            request.Status,
            request.Role,
            cancellationToken);
    }
}
