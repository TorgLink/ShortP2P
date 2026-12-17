using ShortP2P.Client.Data;

namespace ShortP2P.Client.Services.MessengerServers;

/// <summary>Persistence for <see cref="MessengerServerCertificateCache"/> rows.</summary>
public interface IMessengerServerCertificateCacheStore
{
    Task<MessengerServerCertificateCacheEntity?> GetAsync(
        int serverId,
        CancellationToken cancellationToken = default);

    Task UpsertAsync(
        MessengerServerCertificateCacheEntity entity,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(int serverId, CancellationToken cancellationToken = default);
}
