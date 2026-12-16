namespace ShortP2P.MessengerServer.UseCases.Abstractions;

/// <summary>Per-NetworkId sliding-window limiter (1 HTTP request = 1 unit).</summary>
public interface IClientRateLimiter
{
    Task<ClientRateLimitDecision> TryAcquireAsync(
        string networkId,
        CancellationToken cancellationToken = default);
}

public sealed class ClientRateLimitDecision
{
    public bool IsAllowed { get; private init; }

    public int? RetryAfterSeconds { get; private init; }

    public static ClientRateLimitDecision Allow() => new() { IsAllowed = true };

    public static ClientRateLimitDecision Deny(int retryAfterSeconds) => new()
    {
        IsAllowed = false,
        RetryAfterSeconds = Math.Max(1, retryAfterSeconds)
    };
}
