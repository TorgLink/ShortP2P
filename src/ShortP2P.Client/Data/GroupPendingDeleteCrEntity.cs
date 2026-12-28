using SQLite;

namespace ShortP2P.Client.Data;

/// <summary>
/// An incoming moderation DeleteMessage CR waiting for its server quorum result.
/// The original message content is not stored here; only the CR payload and group identity.
/// </summary>
[Table("group_pending_delete_crs")]
public sealed class GroupPendingDeleteCrEntity
{
    /// <summary>ChangeRequest GUID as 32-char hex (N format).</summary>
    [PrimaryKey]
    public string CrId { get; set; } = "";

    [Indexed]
    public int UserId { get; set; }

    [Indexed]
    public string GroupId { get; set; } = "";

    public byte[] PayloadBlob { get; set; } = [];

    public long CreatedUtcTicks { get; set; }
}
