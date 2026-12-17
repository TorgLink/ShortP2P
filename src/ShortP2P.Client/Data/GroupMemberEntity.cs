using SQLite;

namespace ShortP2P.Client.Data;

/// <summary>Membership row for a local group Actual State.</summary>
[Table("group_members")]
public sealed class GroupMemberEntity
{
    [PrimaryKey]
    [AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int UserId { get; set; }

    [Indexed]
    public string GroupId { get; set; } = "";

    [Indexed]
    public string NetworkId { get; set; } = "";

    public string DisplayName { get; set; } = "";

    /// <summary>0=Owner, 1=Admin, 2=Member.</summary>
    public int Role { get; set; }

    /// <summary>0=Active, 1=PendingJoin, 2=Banned, 3=Left, 4=Rejected.</summary>
    public int Status { get; set; }

    public bool IsBot { get; set; }

    /// <summary>BanReasonCode as byte; -1 = none.</summary>
    public int BanReason { get; set; } = -1;

    public string? BanComment { get; set; }
}
