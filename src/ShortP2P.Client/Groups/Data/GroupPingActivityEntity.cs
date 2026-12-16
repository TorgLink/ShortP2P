using SQLite;

namespace ShortP2P.Client.Groups.Data;

/// <summary>Last accepted presence ping per peer NetworkId (quorum N base, §2 №34).</summary>
[Table("group_ping_activity")]
public sealed class GroupPingActivityEntity
{
    [PrimaryKey] [AutoIncrement] public int Id { get; set; }

    [Indexed] public int UserId { get; set; }

    [Indexed] public string GroupId { get; set; } = "";

    [Indexed] public string NetworkId { get; set; } = "";

    public long LastAcceptedPingUtcTicks { get; set; }
}
