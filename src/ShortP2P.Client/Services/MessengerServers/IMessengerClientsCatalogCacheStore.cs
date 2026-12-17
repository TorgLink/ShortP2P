using ShortP2P.Client.Data;

namespace ShortP2P.Client.Services.MessengerServers;

/// <summary>Persistence for the GET /clients directory cache.</summary>
public interface IMessengerClientsCatalogCacheStore
{
    Task<MessengerClientsCatalogCacheEntity?> GetAsync(
        int userId,
        CancellationToken cancellationToken = default);

    Task UpsertAsync(
        MessengerClientsCatalogCacheEntity entity,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(int userId, CancellationToken cancellationToken = default);
}
