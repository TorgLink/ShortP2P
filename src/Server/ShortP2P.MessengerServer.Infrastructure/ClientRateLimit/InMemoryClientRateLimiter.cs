using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using ShortP2P.MessengerServer.UseCases.Abstractions;

namespace ShortP2P.MessengerServer.Infrastructure.ClientRateLimit;

/// <summary>In-process sliding-window limiter keyed by client NetworkId.</summary>
public sealed class InMemoryClientRateLimiter(
    IOptionsMonitor<ClientRateLimitOptions> options,
    IClock clock) : IClientRateLimiter
{
    private readonly ConcurrentDictionary<string, WindowBucket> _buckets = new(StringComparer.Ordinal);

    public Task<ClientRateLimitDecision> TryAcquireAsync(
        string networkId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(networkId))
            return Task.FromResult(ClientRateLimitDecision.Allow());

        var opts = options.CurrentValue;
        if (!opts.Enabled)
            return Task.FromResult(ClientRateLimitDecision.Allow());

        var limit = Math.Max(1, opts.RequestsPerWindow);
        var window = opts.Window <= TimeSpan.Zero ? TimeSpan.FromMinutes(1) : opts.Window;
        var now = clock.UtcNow;
        var bucket = _buckets.GetOrAdd(networkId.Trim(), _ => new WindowBucket());

        lock (bucket.Gate)
        {
            var threshold = now - window;
            while (bucket.Hits.Count > 0 && bucket.Hits.Peek() < threshold)
                bucket.Hits.Dequeue();

            if (bucket.Hits.Count >= limit)
            {
                var oldest = bucket.Hits.Peek();
                var retryAfter = (int)Math.Ceiling((oldest + window - now).TotalSeconds);
                return Task.FromResult(ClientRateLimitDecision.Deny(retryAfter));
            }

            bucket.Hits.Enqueue(now);
            return Task.FromResult(ClientRateLimitDecision.Allow());
        }
    }

    private sealed class WindowBucket
    {
        public object Gate { get; } = new();
        public Queue<DateTime> Hits { get; } = new();
    }
}
