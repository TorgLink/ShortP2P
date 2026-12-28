using SQLite;

namespace ShortP2P.Client.Data;

/// <summary>
/// A pending automatic quorum vote (approve or reject) for one group CR.
/// For a negative vote only the group/CR identifiers and outcome are retained; the
/// invalid CR body is never stored here.
/// </summary>
[Table("group_pending_cr_votes")]
public sealed class GroupPendingVoteEntity
{
    /// <summary>ChangeRequest GUID as 32-char hex (N format).</summary>
    [PrimaryKey]
    public string CrId { get; set; } = "";

    [Indexed]
    public int UserId { get; set; }

    [Indexed]
    public string GroupId { get; set; } = "";

    public bool Approve { get; set; }

    public long CreatedUtcTicks { get; set; }
}
