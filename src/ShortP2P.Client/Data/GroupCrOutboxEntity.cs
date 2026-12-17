using SQLite;

namespace ShortP2P.Client.Data;

/// <summary>One outbound group CR / StatePublish waiting for per-target delivery.</summary>
[Table("group_cr_outbox")]
public sealed class GroupCrOutboxEntity
{
    [PrimaryKey]
    public string OutboxId { get; set; } = "";

    [Indexed]
    public int UserId { get; set; }

    [Indexed]
    public string GroupId { get; set; } = "";

    /// <summary>Idempotent CR id (GUID N). Same id must not create a second outbox row.</summary>
    [Indexed]
    public string CrId { get; set; } = "";

    public string ChangeType { get; set; } = "";

    public byte[] PayloadBlob { get; set; } = [];

    /// <summary>0=State, 1=Ephemeral.</summary>
    public byte RetentionClass { get; set; }

    public long CreatedUtcTicks { get; set; }

    [Indexed]
    public long NextAttemptUtcTicks { get; set; }
}
