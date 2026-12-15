using Microsoft.Extensions.Options;
using ShortP2P.MessengerServer.UseCases.Abstractions;

namespace ShortP2P.MessengerServer.UseCases.ClientRateLimit;

/// <summary>Rejects clients that exceed per-NetworkId RPM with TooManyRequests (429).</summary>
public sealed class ClientRateLimitGuard(
    IClientRateLimiter limiter,
    IOptions<ClientRateLimitOptions> options)
{
    public async Task EnsureAllowedAsync(
        string networkId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(networkId))
            return;

        if (!options.Value.Enabled)
            return;

        var decision = await limiter
            .TryAcquireAsync(networkId.Trim(), cancellationToken)
            .ConfigureAwait(false);
        if (decision.IsAllowed)
            return;

        throw UseCaseException.TooManyRequests(
            "Client rate limit exceeded.",
            decision.RetryAfterSeconds);
    }
}
