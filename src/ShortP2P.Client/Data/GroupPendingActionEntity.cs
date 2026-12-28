using SQLite;

namespace ShortP2P.Client.Data;

/// <summary>
/// A validated quorum-governed group CR waiting for the server quorum result (TRL-109).
/// The body is stored only after signature and group validation; no action is applied
/// from this row until the quorum reports acceptance.
/// </summary>
[Table("group_pending_cr_actions")]
public sealed class GroupPendingActionEntity
{
    /// <summary>ChangeRequest GUID as 32-char hex (N format).</summary>
    [PrimaryKey]
    public string CrId { get; set; } = "";

    [Indexed]
    public int UserId { get; set; }

    [Indexed]
    public string GroupId { get; set; } = "";

    public string ChangeType { get; set; } = "";

    public byte[] PayloadBlob { get; set; } = [];

    public long CreatedUtcTicks { get; set; }
}
