using ShortP2P.MessengerServer.Contracts.Dtos;
using ShortP2P.MessengerServer.UseCases.Abstractions;

namespace ShortP2P.MessengerServer.UseCases.Groups;

public sealed class OpenGroupQuorumUseCase(IGroupAdmissionStore store)
{
    public Task ExecuteAsync(OpenGroupQuorumRequest request, CancellationToken cancellationToken = default) =>
        store.OpenQuorumAsync(request, cancellationToken);
}
