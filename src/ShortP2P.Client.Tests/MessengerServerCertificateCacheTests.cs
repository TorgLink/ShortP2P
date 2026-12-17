using ShortP2P.Client.Data;
using ShortP2P.Client.Services.MessengerServers;

namespace ShortP2P.Client.Tests;

public class MessengerServerCertificateCacheTests
{
    [Fact]
    public async Task TryGetValid_hit_within_ttl_when_pin_matches()
    {
        var cache = CreateMemoryCache();
        var now = DateTime.UtcNow;
        await cache.StoreVerifiedMatchAsync(1, "AA:BB", now);

        var (hit, fp) = await cache.TryGetValidAsync(1, "aabb", now.AddMinutes(30));
        Assert.True(hit);
        Assert.Equal(
            MessengerServerConnection.NormalizeFingerprint("AA:BB"),
            MessengerServerConnection.NormalizeFingerprint(fp));
    }

    [Fact]
    public async Task TryGetValid_miss_after_ttl()
    {
        var cache = CreateMemoryCache();
        var now = DateTime.UtcNow;
        await cache.StoreVerifiedMatchAsync(1, "AA:BB", now);

        var (hit, _) = await cache.TryGetValidAsync(
            1, "AA:BB", now.Add(MessengerServerCertificateCache.Ttl).AddSeconds(1));
        Assert.False(hit);
    }

    [Fact]
    public async Task TryGetValid_miss_when_pin_changes()
    {
        var cache = CreateMemoryCache();
        var now = DateTime.UtcNow;
        await cache.StoreVerifiedMatchAsync(1, "AA:BB", now);

        var (hit, _) = await cache.TryGetValidAsync(1, "CC:DD", now.AddMinutes(1));
        Assert.False(hit);
    }

    [Fact]
    public async Task Suspicious_change_is_not_stored_as_verified_and_needs_confirmation()
    {
        var cache = CreateMemoryCache();
        var now = DateTime.UtcNow;
        await cache.StoreVerifiedMatchAsync(2, "AA:BB", now);

        var (confirmed1, n1) = await cache.RecordSuspiciousFingerprintChangeAsync(
            2, "AA:BB", "EE:FF", now);
        Assert.False(confirmed1);
        Assert.Equal(1, n1);
        Assert.False((await cache.TryGetValidAsync(2, "AA:BB", now)).hit);
        Assert.False(
            (await cache.TryGetValidAsync(2, "EE:FF", now)).hit,
            "alien fingerprint must never become a cache hit");

        var (confirmed2, n2) = await cache.RecordSuspiciousFingerprintChangeAsync(
            2, "AA:BB", "EE:FF", now.AddSeconds(1));
        Assert.True(confirmed2);
        Assert.Equal(2, n2);
    }

    [Fact]
    public async Task Different_alien_fingerprint_resets_observation_count()
    {
        var cache = CreateMemoryCache();
        var now = DateTime.UtcNow;

        var (c1, n1) = await cache.RecordSuspiciousFingerprintChangeAsync(3, "AA:BB", "EE:FF", now);
        Assert.False(c1);
        Assert.Equal(1, n1);
        var (c2, n2) = await cache.RecordSuspiciousFingerprintChangeAsync(
            3, "AA:BB", "11:22", now.AddSeconds(1));
        Assert.False(c2);
        Assert.Equal(1, n2);
    }

    [Fact]
    public async Task Verified_match_clears_suspicious_observations()
    {
        var cache = CreateMemoryCache();
        var now = DateTime.UtcNow;
        await cache.RecordSuspiciousFingerprintChangeAsync(4, "AA:BB", "EE:FF", now);

        await cache.StoreVerifiedMatchAsync(4, "AA:BB", now.AddSeconds(1));
        var (confirmed, n) = await cache.RecordSuspiciousFingerprintChangeAsync(
            4, "AA:BB", "EE:FF", now.AddSeconds(2));
        Assert.False(confirmed);
        Assert.Equal(1, n);
    }

    [Fact]
    public async Task Sqlite_store_survives_restart()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sp2p-cert-cache-{Guid.NewGuid():N}.db");
        try
        {
            var now = DateTime.UtcNow;
            {
                var db = new AppDatabase(path);
                var cache = new MessengerServerCertificateCache(
                    new SqliteMessengerServerCertificateCacheStore(db));
                await cache.StoreVerifiedMatchAsync(42, "AA:BB:CC", now);
                var (hit, _) = await cache.TryGetValidAsync(42, "aabbcc", now.AddMinutes(5));
                Assert.True(hit);
            }

            // New AppDatabase + cache instance = process restart.
            {
                var db = new AppDatabase(path);
                var cache = new MessengerServerCertificateCache(
                    new SqliteMessengerServerCertificateCacheStore(db));
                var (hit, fp) = await cache.TryGetValidAsync(42, "AA:BB:CC", now.AddMinutes(10));
                Assert.True(hit);
                Assert.Equal(
                    MessengerServerConnection.NormalizeFingerprint("AA:BB:CC"),
                    MessengerServerConnection.NormalizeFingerprint(fp));
            }
        }
        finally
        {
            TryDeleteDb(path);
        }
    }

    [Fact]
    public async Task Sqlite_suspicious_observations_survive_restart()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sp2p-cert-sus-{Guid.NewGuid():N}.db");
        try
        {
            var now = DateTime.UtcNow;
            {
                var db = new AppDatabase(path);
                var cache = new MessengerServerCertificateCache(
                    new SqliteMessengerServerCertificateCacheStore(db));
                var (confirmed, n) = await cache.RecordSuspiciousFingerprintChangeAsync(
                    7, "AA:BB", "EE:FF", now);
                Assert.False(confirmed);
                Assert.Equal(1, n);
            }

            {
                var db = new AppDatabase(path);
                var cache = new MessengerServerCertificateCache(
                    new SqliteMessengerServerCertificateCacheStore(db));
                var (confirmed, n) = await cache.RecordSuspiciousFingerprintChangeAsync(
                    7, "AA:BB", "EE:FF", now.AddSeconds(2));
                Assert.True(confirmed);
                Assert.Equal(2, n);
            }
        }
        finally
        {
            TryDeleteDb(path);
        }
    }

    private static MessengerServerCertificateCache CreateMemoryCache() =>
        new(new MemoryMessengerServerCertificateCacheStore());

    private static void TryDeleteDb(string path)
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
                // best-effort cleanup
            }
        }
    }
}
