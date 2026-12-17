using ShortP2P.Client.Data;

namespace ShortP2P.Client.Services.MessengerServers;

/// <summary>SQLite-backed GET /clients catalog cache in <see cref="AppDatabase"/>.</summary>
public sealed class SqliteMessengerClientsCatalogCacheStore(AppDatabase appDatabase)
    : IMessengerClientsCatalogCacheStore
{
    private readonly AppDatabase _db = appDatabase ?? throw new ArgumentNullException(nameof(appDatabase));

    public Task<MessengerClientsCatalogCacheEntity?> GetAsync(
        int userId,
        CancellationToken cancellationToken = default) =>
        _db.ReadAsync<MessengerClientsCatalogCacheEntity?>(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await conn.FindAsync<MessengerClientsCatalogCacheEntity>(userId).ConfigureAwait(false);
        });

    public Task UpsertAsync(
        MessengerClientsCatalogCacheEntity entity,
        CancellationToken cancellationToken = default)
    {
        Require.NotNull(entity);
        if (entity.UserId <= 0)
            throw new ArgumentException("UserId is required.", nameof(entity));

        return _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = await conn.FindAsync<MessengerClientsCatalogCacheEntity>(entity.UserId)
                .ConfigureAwait(false);
            if (existing == null)
                await conn.InsertAsync(entity).ConfigureAwait(false);
            else
                await conn.UpdateAsync(entity).ConfigureAwait(false);
        });
    }

    public Task DeleteAsync(int userId, CancellationToken cancellationToken = default) =>
        _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            await conn.DeleteAsync<MessengerClientsCatalogCacheEntity>(userId).ConfigureAwait(false);
        });
}
