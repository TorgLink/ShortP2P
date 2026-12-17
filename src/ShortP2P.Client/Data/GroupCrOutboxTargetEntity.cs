using SQLite;

namespace ShortP2P.Client.Data;

/// <summary>Per-target delivery state for a <see cref="GroupCrOutboxEntity"/>.</summary>
[Table("group_cr_outbox_targets")]
public sealed class GroupCrOutboxTargetEntity
{
    [PrimaryKey]
    [AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public string OutboxId { get; set; } = "";

    /// <summary><see cref="GroupCrOutboxTargetKind"/>.</summary>
    public string TargetKind { get; set; } = "";

    /// <summary>
    /// Stable target key: for MessengerServer = BaseUrl|FingerprintSha256;
    /// for peers = NetworkId.
    /// </summary>
    [Indexed]
    public string TargetKey { get; set; } = "";

    /// <summary><see cref="GroupCrOutboxTargetStatus"/> as int.</summary>
    [Indexed]
    public int Status { get; set; }

    public int Attempts { get; set; }

    public string? LastError { get; set; }

    public long LastAttemptUtcTicks { get; set; }
}
