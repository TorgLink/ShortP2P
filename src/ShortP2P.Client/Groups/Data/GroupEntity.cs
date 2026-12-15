using SQLite;

namespace ShortP2P.Client.Groups.Data;

[Table("group_actual_state")]
public sealed class GroupEntity
{
    [PrimaryKey] public string GroupId { get; set; } = "";

    [Indexed] public int UserId { get; set; }

    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    public string? AvatarId { get; set; }

    /// <summary><see cref="Wire.GroupLifecycleStatus"/> as byte.</summary>
    public int Status { get; set; }

    public string OwnerNetworkId { get; set; } = "";

    /// <summary>JSON-serialized <see cref="Models.AttachmentPolicy"/>.</summary>
    public string AttachmentPolicyJson { get; set; } = "";

    public long UpdatedUtcTicks { get; set; }
}
