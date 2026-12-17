using System.Collections.Concurrent;
using ShortP2P.Client.Data;

namespace ShortP2P.Client.Services.MessengerServers;

/// <summary>In-memory store for unit tests (same interface as SQLite).</summary>
public sealed class MemoryMessengerServerCertificateCacheStore : IMessengerServerCertificateCacheStore
{
    private readonly ConcurrentDictionary<int, MessengerServerCertificateCacheEntity> _rows = new();

    public Task<MessengerServerCertificateCacheEntity?> GetAsync(
        int serverId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _rows.TryGetValue(serverId, out var row);
        return Task.FromResult(Clone(row));
    }

    public Task UpsertAsync(
        MessengerServerCertificateCacheEntity entity,
        CancellationToken cancellationToken = default)
    {
        Require.NotNull(entity);
        cancellationToken.ThrowIfCancellationRequested();
        _rows[entity.ServerId] = Clone(entity)!;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(int serverId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _rows.TryRemove(serverId, out _);
        return Task.CompletedTask;
    }

    private static MessengerServerCertificateCacheEntity? Clone(MessengerServerCertificateCacheEntity? src)
    {
        if (src == null)
            return null;
        return new MessengerServerCertificateCacheEntity
        {
            ServerId = src.ServerId,
            FingerprintSha256 = src.FingerprintSha256,
            ExpiresUtcTicks = src.ExpiresUtcTicks,
            SuspiciousPinnedFingerprint = src.SuspiciousPinnedFingerprint,
            SuspiciousObservedFingerprint = src.SuspiciousObservedFingerprint,
            SuspiciousCount = src.SuspiciousCount,
            SuspiciousFirstUtcTicks = src.SuspiciousFirstUtcTicks,
            SuspiciousLastUtcTicks = src.SuspiciousLastUtcTicks
        };
    }
}
