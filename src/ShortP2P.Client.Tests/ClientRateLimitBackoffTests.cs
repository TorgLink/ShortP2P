using System.Net;
using ShortP2P.Auth;
using ShortP2P.Auth.Data;
using ShortP2P.Client.Data;
using ShortP2P.Client.Services.MessengerServers;
using ShortP2P.MessengerServer.Http;

namespace ShortP2P.Client.Tests;

public class ClientRateLimitBackoffTests
{
    /// <summary>
    /// delay = min(N * e^(N/2), 60), ceil, at least 1.
    /// N=1 → ~2s; N=2 → ~6s; N=3 → ~14s; N=4 → ~30s; N≥5 → 60s.
    /// </summary>
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 6)]
    [InlineData(3, 14)]
    [InlineData(4, 30)]
    [InlineData(5, 60)]
    [InlineData(6, 60)]
    [InlineData(0, 2)]
    public void ComputeClientRateLimitDelaySeconds_matches_formula(int n, int expectedSeconds)
    {
        Assert.Equal(expectedSeconds, MessengerServerManager.ComputeClientRateLimitDelaySeconds(n));
    }

    [Fact]
    public void RecordClientRateLimit_increments_N_and_applies_cooloff()
    {
        var manager = CreateManager();

        var d1 = manager.RecordClientRateLimit(7);
        Assert.Equal(TimeSpan.FromSeconds(2), d1);
        Assert.True(manager.IsClientRateLimited(7));
        Assert.Equal(1, manager.GetRankStats(7).ConsecutiveClientRateLimits);
        Assert.False(manager.IsServerAvailable(7));
        Assert.True(manager.GetClientRateLimitDelay(7) > TimeSpan.Zero);

        var d2 = manager.RecordClientRateLimit(7);
        Assert.Equal(TimeSpan.FromSeconds(6), d2);
        Assert.Equal(2, manager.GetRankStats(7).ConsecutiveClientRateLimits);
    }

    [Fact]
    public void RecordRequestSuccess_resets_rate_limit_cooloff()
    {
        var manager = CreateManager();
        manager.RecordClientRateLimit(3);
        manager.RecordClientRateLimit(3);
        Assert.True(manager.IsClientRateLimited(3));
        Assert.Equal(2, manager.GetRankStats(3).ConsecutiveClientRateLimits);

        manager.RecordRequestSuccess(3);

        Assert.False(manager.IsClientRateLimited(3));
        Assert.Equal(0, manager.GetRankStats(3).ConsecutiveClientRateLimits);
        Assert.Null(manager.GetRankStats(3).RateLimitedUntilUtc);
        Assert.Equal(TimeSpan.Zero, manager.GetClientRateLimitDelay(3));
        Assert.True(manager.IsServerAvailable(3));
    }

    [Fact]
    public void RankStats_IsAvailable_ignores_rate_limit_cooloff()
    {
        var stats = new MessengerServerRankStats
        {
            RateLimitedUntilUtc = DateTime.UtcNow.AddSeconds(30)
        };
        Assert.True(stats.IsClientRateLimited(DateTime.UtcNow));
        Assert.True(stats.IsAvailable, "cooloff must not drop the server from the available list");

        stats.ConsecutiveFailures = MessengerServerRankStats.UnavailableAfterFailures;
        Assert.False(stats.IsAvailable);
    }

    [Fact]
    public void IsClientRateLimitException_detects_429_and_error_code()
    {
        var byStatus = new MessengerServerApiException(
            HttpStatusCode.TooManyRequests,
            null,
            "Client rate limit exceeded");
        var byCode = new MessengerServerApiException(
            HttpStatusCode.Forbidden,
            "TooManyRequests",
            "throttled");
        var other = new MessengerServerApiException(
            HttpStatusCode.BadRequest,
            "BadRequest",
            "nope");

        Assert.True(MessengerServerManager.IsClientRateLimitException(byStatus));
        Assert.True(MessengerServerManager.IsClientRateLimitException(byCode));
        Assert.False(MessengerServerManager.IsClientRateLimitException(other));
        Assert.False(MessengerServerManager.IsClientRateLimitException(new InvalidOperationException("x")));
    }

    private static MessengerServerManager CreateManager()
    {
        var storage = new MemorySessionStorage();
        return new MessengerServerManager(
            new StubMessengerServerRepository(),
            new AuthService(new StubUserAuthRepository(), storage),
            new DeviceIdProvider(storage),
            new MemoryMessengerServerCertificateCacheStore());
    }

    private sealed class MemorySessionStorage : ISessionStorage
    {
        private readonly Dictionary<string, string> _map = new(StringComparer.Ordinal);

        public Task<string?> GetAsync(string key) =>
            Task.FromResult(_map.TryGetValue(key, out var v) ? v : null);

        public Task SetAsync(string key, string value)
        {
            _map[key] = value;
            return Task.CompletedTask;
        }

        public void Remove(string key) => _map.Remove(key);
    }

    private sealed class StubUserAuthRepository : IUserAuthRepository
    {
        public Task<UserEntity?> FindByNicknameAsync(string nickname, CancellationToken cancellationToken = default) =>
            Task.FromResult<UserEntity?>(null);

        public Task<UserEntity?> FindByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult<UserEntity?>(null);

        public Task<UserEntity?> FindByNetworkIdShortAsync(string networkIdShort, CancellationToken cancellationToken = default) =>
            Task.FromResult<UserEntity?>(null);

        public Task InsertUserAsync(UserEntity user, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task UpdateUserAsync(UserEntity user, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class StubMessengerServerRepository : IMessengerServerRepository
    {
        public Task<IReadOnlyList<MessengerServerEntity>> ListByUserAsync(
            int userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MessengerServerEntity>>([]);

        public Task<MessengerServerEntity?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult<MessengerServerEntity?>(null);

        public Task<MessengerServerEntity?> FindByUserAndBaseUrlAsync(
            int userId,
            string baseUrl,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<MessengerServerEntity?>(null);

        public Task<int> CountByUserAsync(int userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<MessengerServerEntity> InsertAsync(
            MessengerServerEntity entity,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(entity);

        public Task UpdateAsync(MessengerServerEntity entity, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task DeleteAsync(int id, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task DeleteAllByUserAsync(int userId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
