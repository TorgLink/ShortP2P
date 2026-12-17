using SQLite;

namespace ShortP2P.Client.Data;

/// <summary>
/// Persisted messenger-server certificate verify cache (success TTL + suspicious alien observations).
/// Keyed by <see cref="ServerId"/> (= <see cref="MessengerServerEntity.Id"/>).
/// </summary>
[Table("messenger_server_certificate_cache")]
public sealed class MessengerServerCertificateCacheEntity
{
    [PrimaryKey]
    public int ServerId { get; set; }

    /// <summary>Normalized fingerprint from last pin-matching verify; empty when no success entry.</summary>
    public string FingerprintSha256 { get; set; } = "";

    /// <summary>UTC ticks when the success entry expires; 0 when none.</summary>
    public long ExpiresUtcTicks { get; set; }

    public string SuspiciousPinnedFingerprint { get; set; } = "";
    public string SuspiciousObservedFingerprint { get; set; } = "";
    public int SuspiciousCount { get; set; }
    public long SuspiciousFirstUtcTicks { get; set; }
    public long SuspiciousLastUtcTicks { get; set; }
}
