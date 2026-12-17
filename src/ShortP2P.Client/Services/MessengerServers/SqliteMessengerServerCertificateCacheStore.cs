using ShortP2P.Client.Data;

namespace ShortP2P.Client.Services.MessengerServers;

/// <summary>SQLite-backed certificate cache rows in the client <see cref="AppDatabase"/>.</summary>
public sealed class SqliteMessengerServerCertificateCacheStore(AppDatabase appDatabase)
    : IMessengerServerCertificateCacheStore
{
    private readonly AppDatabase _db = appDatabase ?? throw new ArgumentNullException(nameof(appDatabase));

    public Task<MessengerServerCertificateCacheEntity?> GetAsync(
        int serverId,
        CancellationToken cancellationToken = default) =>
        _db.ReadAsync<MessengerServerCertificateCacheEntity?>(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await conn.FindAsync<MessengerServerCertificateCacheEntity>(serverId).ConfigureAwait(false);
        });

    public Task UpsertAsync(
        MessengerServerCertificateCacheEntity entity,
        CancellationToken cancellationToken = default)
    {
        Require.NotNull(entity);
        if (entity.ServerId <= 0)
            throw new ArgumentException("ServerId is required.", nameof(entity));

        return _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = await conn.FindAsync<MessengerServerCertificateCacheEntity>(entity.ServerId)
                .ConfigureAwait(false);
            if (existing == null)
                await conn.InsertAsync(entity).ConfigureAwait(false);
            else
                await conn.UpdateAsync(entity).ConfigureAwait(false);
        });
    }

    public Task DeleteAsync(int serverId, CancellationToken cancellationToken = default) =>
        _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            await conn.DeleteAsync<MessengerServerCertificateCacheEntity>(serverId).ConfigureAwait(false);
        });
}
