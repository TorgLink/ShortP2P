using Microsoft.Extensions.Options;
using ShortP2P.MessengerServer.Infrastructure.ClientRateLimit;
using ShortP2P.MessengerServer.Tests.Fakes;
using ShortP2P.MessengerServer.UseCases;
using ShortP2P.MessengerServer.UseCases.Abstractions;
using ShortP2P.MessengerServer.UseCases.ClientRateLimit;

namespace ShortP2P.MessengerServer.Tests.ClientRateLimit;

public class InMemoryClientRateLimiterTests
{
    [Fact]
    public async Task Guard_WhenOverLimit_ThrowsTooManyRequests()
    {
        var clock = new FakeClock(new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc));
        var options = new ClientRateLimitOptions
        {
            Enabled = true,
            RequestsPerWindow = 10,
            Window = TimeSpan.FromMinutes(1)
        };
        var limiter = new InMemoryClientRateLimiter(
            new StaticOptionsMonitor<ClientRateLimitOptions>(options),
            clock);
        var guard = new ClientRateLimitGuard(limiter, Options.Create(options));

        for (var i = 0; i < 10; i++)
            await guard.EnsureAllowedAsync("alice");

        var ex = await Assert.ThrowsAsync<UseCaseException>(() => guard.EnsureAllowedAsync("alice"));
        Assert.Equal("TooManyRequests", ex.Code);
    }

    [Fact]
    public async Task Limiter_IsPerNetworkId()
    {
        var clock = new FakeClock(new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc));
        var options = new ClientRateLimitOptions
        {
            Enabled = true,
            RequestsPerWindow = 2,
            Window = TimeSpan.FromMinutes(1)
        };
        var limiter = new InMemoryClientRateLimiter(
            new StaticOptionsMonitor<ClientRateLimitOptions>(options),
            clock);

        Assert.True((await limiter.TryAcquireAsync("alice")).IsAllowed);
        Assert.True((await limiter.TryAcquireAsync("alice")).IsAllowed);
        Assert.False((await limiter.TryAcquireAsync("alice")).IsAllowed);
        Assert.True((await limiter.TryAcquireAsync("bob")).IsAllowed);
    }

    private sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue { get; } = value;

        public T Get(string? name) => CurrentValue;

        public IDisposable OnChange(Action<T, string?> listener) => NullDisposable.Instance;

        private sealed class NullDisposable : IDisposable
        {
            public static readonly NullDisposable Instance = new();
            public void Dispose() { }
        }
    }
}
