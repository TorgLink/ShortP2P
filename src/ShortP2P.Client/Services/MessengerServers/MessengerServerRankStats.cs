namespace ShortP2P.Client.Services.MessengerServers;

/// <summary>Live ranking metrics for a messenger server (in-memory, per client session).</summary>
public sealed class MessengerServerRankStats
{
    /// <summary>Consecutive failed HTTP calls of any kind; reset on success.</summary>
    public int ConsecutiveFailures { get; set; }

    /// <summary>
    /// Consecutive HTTP 429 / TooManyRequests from this server; reset on success.
    /// Drives client cooloff: <c>min(N * e^(N/2), 60)</c> seconds.
    /// </summary>
    public int ConsecutiveClientRateLimits { get; set; }

    /// <summary>Do not send HTTP to this server until this UTC time (client rate-limit cooloff).</summary>
    public DateTime? RateLimitedUntilUtc { get; set; }

    /// <summary>Last successful KeepAlive round-trip, milliseconds. Null if never measured.</summary>
    public long? LastKeepAliveRttMs { get; set; }

    public DateTime? LastSuccessUtc { get; set; }

    public DateTime? LastFailureUtc { get; set; }

    /// <summary>
    /// Soft threshold so one transient HTTP blip (or a cancelled overlapping poll) does not
    /// drop the server from <c>FilterAvailable</c> / header Connected state.
    /// </summary>
    public const int UnavailableAfterFailures = 3;

    /// <summary>True when cooloff from client rate limit is still active.</summary>
    public bool IsClientRateLimited(DateTime utcNow) =>
        RateLimitedUntilUtc is { } until && utcNow < until;

    /// <summary>
    /// True until several consecutive tracked requests fail.
    /// Rate-limit cooloff is separate (<see cref="IsClientRateLimited"/>): throttling must not
    /// look like the server vanished from the available list / header Connected state.
    /// </summary>
    public bool IsAvailable => ConsecutiveFailures < UnavailableAfterFailures;
}

/// <summary>
/// Rank order: available first (fewer consecutive failures), then lower KeepAlive RTT.
/// </summary>
public static class MessengerServerRankComparer
{
    public static int Compare(MessengerServerRankStats? a, MessengerServerRankStats? b)
    {
        a ??= new MessengerServerRankStats();
        b ??= new MessengerServerRankStats();

        var failCmp = a.ConsecutiveFailures.CompareTo(b.ConsecutiveFailures);
        if (failCmp != 0)
            return failCmp;

        var rttA = a.LastKeepAliveRttMs ?? long.MaxValue;
        var rttB = b.LastKeepAliveRttMs ?? long.MaxValue;
        return rttA.CompareTo(rttB);
    }
}
