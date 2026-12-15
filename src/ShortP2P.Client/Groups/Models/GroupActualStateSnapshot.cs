using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Models;

/// <summary>
/// Full Actual State dump for a newcomer (§2 №32) plus quorum voter signatures over the snapshot hash (§2 №33).
/// Owner-only signature is not sufficient.
/// </summary>
public sealed class GroupActualStateSnapshot
{
    public required Guid GroupId { get; init; }
    public required string Name { get; init; }
    public string Description { get; set; } = "";
    public string? AvatarId { get; set; }
    public GroupLifecycleStatus Status { get; set; } = GroupLifecycleStatus.Active;
    public required string OwnerNetworkId { get; init; }
    public required AttachmentPolicy AttachmentPolicy { get; init; }
    public required IReadOnlyList<GroupMembership> Members { get; init; }
    public required DateTime SnapshotUtc { get; init; }
    /// <summary>ChangeRequestId of the last applied CR that produced this state (optional audit link).</summary>
    public Guid? SourceChangeRequestId { get; set; }
    /// <summary>Blake3 / digest of canonical dump bytes (hex lowercase).</summary>
    public string SnapshotHashHex { get; set; } = "";
    public IList<GroupSnapshotVoterSignature> VoterSignatures { get; set; } = new List<GroupSnapshotVoterSignature>();
}

public sealed class GroupSnapshotVoterSignature
{
    public required string VoterNetworkId { get; init; }
    public string VoterFingerprint { get; set; } = "";
    public required byte[] Signature { get; init; }
}
