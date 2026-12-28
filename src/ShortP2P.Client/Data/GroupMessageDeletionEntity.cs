using SQLite;

namespace ShortP2P.Client.Data;

/// <summary>
/// Minimal hard-delete marker for an accepted DeleteMessage CR (TRL-107).
/// The message row and its content are physically removed; only the identity needed
/// to reject a late Add/Edit replay is retained.
/// </summary>
[Table("group_message_deletions")]
public sealed class GroupMessageDeletionEntity
{
    /// <summary>Deleted message GUID as 32-char hex (N format).</summary>
    [PrimaryKey]
    public string MessageId { get; set; } = "";

    [Indexed]
    public int UserId { get; set; }

    [Indexed]
    public string GroupId { get; set; } = "";

    public long DeletedUtcTicks { get; set; }

    public string? DeletedByNetworkId { get; set; }

    /// <summary>Id of the accepted DeleteMessage CR (GUID N).</summary>
    public string? DeleteCrId { get; set; }
}
