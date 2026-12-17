using ShortP2P.Client.Data;
using ShortP2P.Client.Services.MessengerServers;
using ShortP2P.MessengerServer.Contracts.Dtos;

namespace ShortP2P.Client.Tests;

public class MessengerClientsCatalogCacheTests
{
    [Fact]
    public async Task TryGetValid_hit_within_three_minute_ttl()
    {
        var cache = new MessengerClientsCatalogCache(new MemoryMessengerClientsCatalogCacheStore());
        var now = DateTime.UtcNow;
        var clients = new[]
        {
            new ClientPresenceDto
            {
                NetworkId = "aa:bb",
                Nick = "bob",
                Status = ClientPresenceDto.StatusOnline,
                LastSeenAtUtc = now,
                VisibleForSearch = true
            }
        };
        await cache.StoreAsync(1, clients, now);

        var hit = await cache.TryGetValidAsync(1, now.AddMinutes(2));
        Assert.NotNull(hit);
        Assert.Single(hit);
        Assert.Equal("aa:bb", hit[0].NetworkId);
    }

    [Fact]
    public async Task TryGetValid_miss_after_ttl()
    {
        var cache = new MessengerClientsCatalogCache(new MemoryMessengerClientsCatalogCacheStore());
        var now = DateTime.UtcNow;
        await cache.StoreAsync(1, [], now);

        var hit = await cache.TryGetValidAsync(1, now.Add(MessengerClientsCatalogCache.Ttl).AddSeconds(1));
        Assert.Null(hit);
    }

    [Fact]
    public async Task Sqlite_store_survives_restart_within_ttl()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sp2p-clients-cache-{Guid.NewGuid():N}.db");
        try
        {
            var now = DateTime.UtcNow;
            var clients = new[]
            {
                new ClientPresenceDto
                {
                    NetworkId = "11:22",
                    Nick = "carol",
                    Status = ClientPresenceDto.StatusOffline,
                    LastSeenAtUtc = now,
                    VisibleForSearch = true
                }
            };

            {
                var db = new AppDatabase(path);
                var cache = new MessengerClientsCatalogCache(
                    new SqliteMessengerClientsCatalogCacheStore(db));
                await cache.StoreAsync(9, clients, now);
            }

            {
                var db = new AppDatabase(path);
                var cache = new MessengerClientsCatalogCache(
                    new SqliteMessengerClientsCatalogCacheStore(db));
                var hit = await cache.TryGetValidAsync(9, now.AddMinutes(1));
                Assert.NotNull(hit);
                Assert.Single(hit);
                Assert.Equal("11:22", hit[0].NetworkId);
                Assert.Equal("carol", hit[0].Nick);
            }
        }
        finally
        {
            foreach (var p in new[] { path, path + "-wal", path + "-shm" })
            {
                try
                {
                    if (File.Exists(p))
                        File.Delete(p);
                }
                catch
                {
                    // best-effort
                }
            }
        }
    }
}
