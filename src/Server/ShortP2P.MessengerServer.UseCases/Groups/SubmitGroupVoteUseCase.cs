using ShortP2P.MessengerServer.Contracts.Dtos;
using ShortP2P.MessengerServer.UseCases.Abstractions;

namespace ShortP2P.MessengerServer.UseCases.Groups;

public sealed class SubmitGroupVoteUseCase(IGroupAdmissionStore store)
{
    public Task<GroupQuorumStatusDto> ExecuteAsync(
        SubmitGroupVoteRequest request,
        CancellationToken cancellationToken = default) =>
        store.SubmitVoteAsync(request, cancellationToken);
}
