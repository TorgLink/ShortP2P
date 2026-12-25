using System.Collections.Concurrent;
using ShortP2P.Client.Data;

namespace ShortP2P.Client.Services.MessengerServers;

/// <summary>In-memory GET /clients catalog cache for unit tests.</summary>
public sealed class MemoryMessengerClientsCatalogCacheStore : IMessengerClientsCatalogCacheStore
{
    private readonly ConcurrentDictionary<int, MessengerClientsCatalogCacheEntity> _rows = new();

    public Task<MessengerClientsCatalogCacheEntity?> GetAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _rows.TryGetValue(userId, out var row);
        return Task.FromResult(Clone(row));
    }

    public Task UpsertAsync(
        MessengerClientsCatalogCacheEntity entity,
        CancellationToken cancellationToken = default)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity));
        cancellationToken.ThrowIfCancellationRequested();
        _rows[entity.UserId] = Clone(entity)!;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(int userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _rows.TryRemove(userId, out _);
        return Task.CompletedTask;
    }

    private static MessengerClientsCatalogCacheEntity? Clone(MessengerClientsCatalogCacheEntity? src)
    {
        if (src == null)
            return null;
        return new MessengerClientsCatalogCacheEntity
        {
            UserId = src.UserId,
            PayloadJson = src.PayloadJson,
            FetchedUtcTicks = src.FetchedUtcTicks,
            ExpiresUtcTicks = src.ExpiresUtcTicks
        };
    }
}
