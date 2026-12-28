using SQLite;

namespace ShortP2P.Client.Data;

/// <summary>Durable local group chat row (own + peer), including outgoing delivery state.</summary>
[Table("group_local_messages")]
public sealed class GroupLocalMessageEntity
{
    /// <summary>Message GUID as 32-char hex (N format).</summary>
    [PrimaryKey]
    public string MessageId { get; set; } = "";

    [Indexed]
    public int UserId { get; set; }

    [Indexed]
    public string GroupId { get; set; } = "";

    /// <summary>0=Text, 1=Photo, 2=Video, 3=Voice, 4=OtherBinary.</summary>
    public int Kind { get; set; }

    public string SenderDisplayName { get; set; } = "";

    public string? SenderNetworkId { get; set; }

    public long CreatedUtcTicks { get; set; }

    public string? Text { get; set; }

    public string? FileName { get; set; }

    public string? MimeType { get; set; }

    public byte[]? PayloadBlob { get; set; }

    public bool IsOutgoing { get; set; }

    /// <summary>0=Pending, 1=Sent, 2=Delivered/succeeded, 3=Failed.</summary>
    [Indexed]
    public int DeliveryStatus { get; set; }

    public int AttemptCount { get; set; }

    public long NextAttemptUtcTicks { get; set; }

    public long LastAttemptUtcTicks { get; set; }

    public string? LastError { get; set; }

    /// <summary>True after an accepted author edit (TRL-107).</summary>
    public bool IsEdited { get; set; }

    /// <summary>UTC ticks of the latest accepted edit; 0 when never edited.</summary>
    public long EditedUtcTicks { get; set; }

    /// <summary>Id of the latest accepted edit operation (GUID N), for deduplication.</summary>
    public string? EditId { get; set; }

    /// <summary>True after an accepted deletion. Content fields are cleared and the row is a tombstone.</summary>
    [Indexed]
    public bool IsDeleted { get; set; }

    /// <summary>UTC ticks of the accepted deletion; 0 when not deleted.</summary>
    public long DeletedUtcTicks { get; set; }

    public string? DeletedByNetworkId { get; set; }

    /// <summary>Id of the accepted DeleteMessage CR (GUID N).</summary>
    public string? DeleteCrId { get; set; }

    /// <summary>Id of an open moderation DeleteMessage CR (GUID N); content stays until acceptance.</summary>
    public string? PendingDeleteCrId { get; set; }
}
