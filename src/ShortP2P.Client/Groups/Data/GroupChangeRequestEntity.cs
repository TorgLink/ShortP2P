using SQLite;

namespace ShortP2P.Client.Groups.Data;

[Table("group_change_requests")]
public sealed class GroupChangeRequestEntity
{
    [PrimaryKey] public string ChangeRequestId { get; set; } = "";

    [Indexed] public int UserId { get; set; }

    [Indexed] public string GroupId { get; set; } = "";

    /// <summary><see cref="Wire.GroupChangeType"/> as byte.</summary>
    public int ChangeType { get; set; }

    public string InitiatorNetworkId { get; set; } = "";

    public string InitiatorFingerprint { get; set; } = "";

    /// <summary>JSON-serialized <see cref="Models.GroupChangeData"/>.</summary>
    public string ChangeDataJson { get; set; } = "";

    public long CreateUtcTicks { get; set; }

    /// <summary><see cref="Wire.GroupChangeRequestStatus"/> as byte.</summary>
    public int Status { get; set; }
}
