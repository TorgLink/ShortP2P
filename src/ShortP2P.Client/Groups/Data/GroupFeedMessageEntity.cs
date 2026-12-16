using SQLite;

namespace ShortP2P.Client.Groups.Data;

[Table("group_feed_messages")]
public sealed class GroupFeedMessageEntity
{
    [PrimaryKey] public string MessageId { get; set; } = "";

    [Indexed] public int UserId { get; set; }

    [Indexed] public string GroupId { get; set; } = "";

    public string AuthorNetworkId { get; set; } = "";

    public string AuthorFingerprint { get; set; } = "";

    /// <summary><see cref="Wire.GroupMsgKind"/> as byte.</summary>
    public int Kind { get; set; }

    public long TimestampUtcTicks { get; set; }

    public string Text { get; set; } = "";

    public string MimeType { get; set; } = "";

    public int AttachmentSizeBytes { get; set; }

    public bool HardDeleted { get; set; }
}
