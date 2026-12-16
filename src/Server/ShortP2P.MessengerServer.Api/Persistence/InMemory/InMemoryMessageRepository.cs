using ShortP2P.MessengerServer.Domain;
using ShortP2P.MessengerServer.UseCases.Abstractions;

namespace ShortP2P.MessengerServer.Api.Persistence.InMemory;

public sealed class InMemoryMessageRepository(InMemoryMessengerStore store) : IMessageRepository
{
    public Task<Message?> FindByIdAsync(string messageId, CancellationToken cancellationToken = default)
    {
        store.Messages.TryGetValue(messageId, out var message);
        return Task.FromResult(message);
    }

    public Task AddAsync(Message message, CancellationToken cancellationToken = default)
    {
        store.Messages.TryAdd(message.MessageId, message);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Message>> ListByTargetNetworkIdAsync(
        string tgtNetworkId,
        CancellationToken cancellationToken = default)
    {
        var list = store.Messages.Values
            .Where(m => m.ResolveTargetNetworkIds()
                .Any(id => string.Equals(id, tgtNetworkId, StringComparison.Ordinal)))
            .OrderBy(m => m.CreatedUtc)
            .ToArray();
        return Task.FromResult<IReadOnlyList<Message>>(list);
    }

    public Task RemoveByIdsAsync(IReadOnlyCollection<string> messageIds, CancellationToken cancellationToken = default)
    {
        foreach (var id in messageIds)
        {
            store.Messages.TryRemove(id, out _);
            foreach (var key in store.MessageInboxes.Keys.Where(k => k.MessageId == id).ToArray())
                store.MessageInboxes.TryRemove(key, out _);
        }

        return Task.CompletedTask;
    }

    public Task RemoveOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
    {
        var ids = store.Messages.Values
            .Where(m => m.CreatedUtc < cutoffUtc)
            .Select(m => m.MessageId)
            .ToArray();
        return RemoveByIdsAsync(ids, cancellationToken);
    }

    public Task RemoveExpiredByRetentionAsync(
        DateTime stateCutoffUtc,
        DateTime ephemeralCutoffUtc,
        CancellationToken cancellationToken = default)
    {
        var ids = store.Messages.Values
            .Where(m => IsExpired(m.RetentionClass, m.CreatedUtc, stateCutoffUtc, ephemeralCutoffUtc))
            .Select(m => m.MessageId)
            .ToArray();
        return RemoveByIdsAsync(ids, cancellationToken);
    }

    private static bool IsExpired(
        RetentionClass retentionClass,
        DateTime createdUtc,
        DateTime stateCutoffUtc,
        DateTime ephemeralCutoffUtc) =>
        retentionClass == RetentionClass.Ephemeral
            ? createdUtc < ephemeralCutoffUtc
            : createdUtc < stateCutoffUtc;
}
