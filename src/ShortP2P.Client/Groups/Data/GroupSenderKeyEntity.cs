using SQLite;

namespace ShortP2P.Client.Groups.Data;

/// <summary>
/// Per-group sender-key chain state: own key (IsSelf) and each other member's chain key.
/// </summary>
[Table("group_sender_keys")]
public sealed class GroupSenderKeyEntity
{
    [PrimaryKey] [AutoIncrement] public int Id { get; set; }

    [Indexed] public int UserId { get; set; }

    [Indexed] public string GroupId { get; set; } = "";

    /// <summary>Sender NetworkId whose chain this row describes.</summary>
    [Indexed] public string SenderNetworkId { get; set; } = "";

    public bool IsSelf { get; set; }

    /// <summary>Generation / SenderKeyId counter (monotone per sender×group).</summary>
    public long Generation { get; set; }

    public string SenderKeyId { get; set; } = "";

    /// <summary>Raw chain key bytes (never leave the device).</summary>
    public byte[] ChainKey { get; set; } = [];

    public long ChainIndex { get; set; }

    public long UpdatedUtcTicks { get; set; }
}
