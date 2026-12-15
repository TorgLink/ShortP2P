using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Models;

/// <summary>One member row in local Actual State.</summary>
public sealed class GroupMembership
{
    public required Guid GroupId { get; init; }
    public required string NetworkId { get; set; }
    /// <summary>Canonical fingerprint of the member verify key (base64url or hex as stored).</summary>
    public string Fingerprint { get; set; } = "";
    /// <summary>Optional verify material (e.g. public key JSON); not required for every row.</summary>
    public string? PublicKeyMaterial { get; set; }
    public string NickName { get; set; } = "";
    public string? AvatarId { get; set; }
    public bool IsBot { get; set; }
    public GroupRole Role { get; set; } = GroupRole.Member;
    public GroupMemberStatus Status { get; set; } = GroupMemberStatus.Active;
}
