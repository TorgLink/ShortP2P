using System.Text.Json;
using ShortP2P.Client.Data;
using ShortP2P.MessengerServer.Contracts.Dtos;

namespace ShortP2P.Client.Services.MessengerServers;

/// <summary>
/// Persistent cache of merged GET /clients directory (TTL 3 minutes).
/// Backed by SQLite in production via <see cref="IMessengerClientsCatalogCacheStore"/>.
/// </summary>
public sealed class MessengerClientsCatalogCache
{
    public static readonly TimeSpan Ttl = TimeSpan.FromMinutes(3);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly IMessengerClientsCatalogCacheStore _store;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public MessengerClientsCatalogCache(IMessengerClientsCatalogCacheStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public async Task<IReadOnlyList<ClientPresenceDto>?> TryGetValidAsync(
        int userId,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return null;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var row = await _store.GetAsync(userId, cancellationToken).ConfigureAwait(false);
            if (row == null || row.ExpiresUtcTicks <= 0 || utcNow.Ticks >= row.ExpiresUtcTicks)
            {
                if (row != null && utcNow.Ticks >= row.ExpiresUtcTicks)
                    await _store.DeleteAsync(userId, cancellationToken).ConfigureAwait(false);
                return null;
            }

            return Deserialize(row.PayloadJson);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StoreAsync(
        int userId,
        IReadOnlyList<ClientPresenceDto> clients,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entity = new MessengerClientsCatalogCacheEntity
            {
                UserId = userId,
                PayloadJson = JsonSerializer.Serialize(clients, JsonOptions),
                FetchedUtcTicks = utcNow.Ticks,
                ExpiresUtcTicks = utcNow.Add(Ttl).Ticks
            };
            await _store.UpsertAsync(entity, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task InvalidateAsync(int userId, CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _store.DeleteAsync(userId, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static IReadOnlyList<ClientPresenceDto> Deserialize(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            var list = JsonSerializer.Deserialize<List<ClientPresenceDto>>(json, JsonOptions);
            return list ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
