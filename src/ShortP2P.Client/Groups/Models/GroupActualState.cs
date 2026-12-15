using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Models;

/// <summary>Local source of truth for a group after CR + quorum (or snapshot apply).</summary>
public sealed class GroupActualState
{
    public required Guid GroupId { get; init; }
    public required int UserId { get; init; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string? AvatarId { get; set; }
    public GroupLifecycleStatus Status { get; set; } = GroupLifecycleStatus.Active;
    public string OwnerNetworkId { get; set; } = "";
    public AttachmentPolicy AttachmentPolicy { get; set; } = AttachmentPolicy.CreateDefault();
    public long UpdatedUtcTicks { get; set; }
    public IList<GroupMembership> Members { get; set; } = new List<GroupMembership>();

    public GroupMembership? FindMember(string networkId) =>
        Members.FirstOrDefault(m =>
            string.Equals(m.NetworkId, networkId, StringComparison.Ordinal));
}
