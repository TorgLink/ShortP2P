using SQLite;

namespace ShortP2P.Client.Groups.Data;

[Table("group_change_votes")]
public sealed class GroupChangeVoteEntity
{
    [PrimaryKey] [AutoIncrement] public int Id { get; set; }

    [Indexed] public string ChangeRequestId { get; set; } = "";

    [Indexed] public int UserId { get; set; }

    [Indexed] public string VoterNetworkId { get; set; } = "";

    public string VoterFingerprint { get; set; } = "";

    public long VotedUtcTicks { get; set; }

    public byte[]? Signature { get; set; }
}
