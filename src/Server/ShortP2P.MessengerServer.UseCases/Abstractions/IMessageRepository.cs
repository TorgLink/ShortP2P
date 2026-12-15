using ShortP2P.MessengerServer.Domain;

namespace ShortP2P.MessengerServer.UseCases.Abstractions;

public interface IMessageRepository
{
    Task<Message?> FindByIdAsync(string messageId, CancellationToken cancellationToken = default);

    Task AddAsync(Message message, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Message>> ListByTargetNetworkIdAsync(
        string tgtNetworkId,
        CancellationToken cancellationToken = default);

    Task RemoveByIdsAsync(IReadOnlyCollection<string> messageIds, CancellationToken cancellationToken = default);

    Task RemoveOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default);

    /// <summary>
    /// Purge by transparent RetentionClass + CreatedUtc (State vs Ephemeral cutoffs). Does not read ciphertext.
    /// </summary>
    Task RemoveExpiredByRetentionAsync(
        DateTime stateCutoffUtc,
        DateTime ephemeralCutoffUtc,
        CancellationToken cancellationToken = default);
}
