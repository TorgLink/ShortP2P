using SQLite;

namespace ShortP2P.Client.Groups.Data;

[Table("group_memberships")]
public sealed class GroupMembershipEntity
{
    [PrimaryKey] [AutoIncrement] public int Id { get; set; }

    [Indexed] public string GroupId { get; set; } = "";

    [Indexed] public int UserId { get; set; }

    [Indexed] public string NetworkId { get; set; } = "";

    public string Fingerprint { get; set; } = "";

    public string? PublicKeyMaterial { get; set; }

    public string NickName { get; set; } = "";

    public string? AvatarId { get; set; }

    public bool IsBot { get; set; }

    /// <summary><see cref="Wire.GroupRole"/> as byte.</summary>
    public int Role { get; set; }

    /// <summary><see cref="Wire.GroupMemberStatus"/> as byte.</summary>
    public int Status { get; set; }
}
