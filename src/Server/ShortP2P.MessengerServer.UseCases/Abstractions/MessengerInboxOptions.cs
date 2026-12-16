namespace ShortP2P.MessengerServer.UseCases.Abstractions;

/// <summary>Long-poll and retention settings for the messenger inbox.</summary>
public sealed class MessengerInboxOptions
{
    public const string Section = "MessengerInbox";

    private const int DefaultMaxPollTimeoutSeconds = 30;
    private const int DefaultMessageRetentionDays = 30;
    private const int DefaultStateRetentionDays = 183;
    private const int DefaultEphemeralRetentionDays = 1;
    private const double OnlineTimeoutPollMultiplier = 1.5;

    /// <summary>Maximum long-poll wait in seconds (also default when query omits timeout).</summary>
    public int MaxPollTimeoutSeconds { get; set; } = DefaultMaxPollTimeoutSeconds;

    /// <summary>
    /// Legacy unified TTL for chat requests / bot relay and 1:1 traffic that does not use dual-class purge paths.
    /// </summary>
    public TimeSpan MessageRetention { get; set; } = TimeSpan.FromDays(DefaultMessageRetentionDays);

    /// <summary>TTL for <c>RetentionClass.State</c> ciphertext (§2 №18). Default ≤ 6 months.</summary>
    public TimeSpan StateRetention { get; set; } = TimeSpan.FromDays(DefaultStateRetentionDays);

    /// <summary>TTL for <c>RetentionClass.Ephemeral</c> ciphertext / feed blobs (§2 №19, №43). Default ≤ 1 day.</summary>
    public TimeSpan EphemeralRetention { get; set; } = TimeSpan.FromDays(DefaultEphemeralRetentionDays);

    /// <summary>Online if last device touch is within this window (OnlineTimeoutPollMultiplier × max poll).</summary>
    public TimeSpan OnlineTimeout => TimeSpan.FromSeconds(MaxPollTimeoutSeconds * OnlineTimeoutPollMultiplier);
}
