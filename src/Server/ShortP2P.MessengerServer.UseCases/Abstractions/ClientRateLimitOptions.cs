namespace ShortP2P.MessengerServer.UseCases.Abstractions;

/// <summary>Per-NetworkId request rate limit for authenticated client API calls (§2 №35).</summary>
public sealed class ClientRateLimitOptions
{
    public const string Section = "ClientRateLimit";

    public bool Enabled { get; set; } = true;

    /// <summary>Maximum requests allowed per NetworkId inside <see cref="Window"/>.</summary>
    public int RequestsPerWindow { get; set; } = 10;

    /// <summary>Sliding window length (default 1 minute).</summary>
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);
}
