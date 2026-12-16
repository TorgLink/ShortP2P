using SQLite;

namespace ShortP2P.Client.Groups.Data;

/// <summary>
/// Sticky ban row keyed by (UserId, GroupId, NetworkId). Survives Leave and re-Approve until UnbanMember.
/// </summary>
[Table("group_sticky_bans")]
public sealed class GroupStickyBanEntity
{
    [PrimaryKey] [AutoIncrement] public int Id { get; set; }

    [Indexed] public int UserId { get; set; }

    [Indexed] public string GroupId { get; set; } = "";

    [Indexed] public string NetworkId { get; set; } = "";

    /// <summary><see cref="Wire.BanReasonCode"/> as byte.</summary>
    public int BanReason { get; set; }

    public string? BanReasonComment { get; set; }

    public string InitiatorNetworkId { get; set; } = "";

    public long BannedUtcTicks { get; set; }
}
