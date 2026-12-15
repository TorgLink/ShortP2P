using SQLite;

namespace ShortP2P.Client.Groups.Data;

[Table("group_join_requests")]
public sealed class GroupJoinRequestEntity
{
    [PrimaryKey] public string JoinRequestId { get; set; } = "";

    [Indexed] public int UserId { get; set; }

    [Indexed] public string GroupId { get; set; } = "";

    [Indexed] public string ApplicantNetworkId { get; set; } = "";

    public string Fingerprint { get; set; } = "";

    public string? PublicKeyMaterial { get; set; }

    /// <summary><see cref="Wire.GroupJoinRequestStatus"/> as byte.</summary>
    public int Status { get; set; }

    public long CreatedUtcTicks { get; set; }
}
