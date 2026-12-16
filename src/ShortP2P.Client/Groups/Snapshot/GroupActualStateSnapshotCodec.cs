using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ShortP2P.Client.Groups.Engine;
using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Persistence;
using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Snapshot;

/// <summary>
/// Builds a full Actual State dump for newcomers and hashes it for quorum voter signatures (§2 №32–33).
/// </summary>
public static class GroupActualStateSnapshotCodec
{
    /// <summary>Initial capacity for the canonical dump builder (4 KiB).</summary>
    public const int CanonicalDumpBuilderCapacity = 4 * 1024;

    public static GroupActualStateSnapshot BuildDump(
        GroupActualState state,
        DateTime snapshotUtc,
        Guid? sourceChangeRequestId = null)
    {
        Require.NotNull(state);
        var members = state.Members
            .OrderBy(m => GroupIds.Canonical(m.NetworkId), StringComparer.Ordinal)
            .Select(m => new GroupMembership
            {
                GroupId = state.GroupId,
                NetworkId = GroupIds.Canonical(m.NetworkId),
                Fingerprint = m.Fingerprint ?? "",
                PublicKeyMaterial = m.PublicKeyMaterial,
                NickName = m.NickName ?? "",
                AvatarId = m.AvatarId,
                IsBot = m.IsBot,
                Role = m.Role,
                Status = m.Status
            })
            .ToList();

        var snapshot = new GroupActualStateSnapshot
        {
            GroupId = state.GroupId,
            Name = state.Name ?? "",
            Description = state.Description ?? "",
            AvatarId = state.AvatarId,
            Status = state.Status,
            OwnerNetworkId = GroupIds.Canonical(state.OwnerNetworkId),
            AttachmentPolicy = state.AttachmentPolicy.Clone(),
            Members = members,
            SnapshotUtc = snapshotUtc,
            SourceChangeRequestId = sourceChangeRequestId
        };
        snapshot.SnapshotHashHex = ComputeHashHex(snapshot);
        return snapshot;
    }

    /// <summary>Canonical bytes used for snapshot hash (stable across nodes).</summary>
    public static byte[] CanonicalBytes(GroupActualStateSnapshot snapshot)
    {
        Require.NotNull(snapshot);
        var sb = new StringBuilder(CanonicalDumpBuilderCapacity);
        sb.Append("v1\n");
        sb.Append(GroupIds.GuidKey(snapshot.GroupId)).Append('\n');
        sb.Append(snapshot.Name).Append('\n');
        sb.Append(snapshot.Description).Append('\n');
        sb.Append(snapshot.AvatarId ?? "").Append('\n');
        sb.Append(((byte)snapshot.Status).ToString(CultureInfo.InvariantCulture)).Append('\n');
        sb.Append(GroupIds.Canonical(snapshot.OwnerNetworkId)).Append('\n');
        var p = snapshot.AttachmentPolicy;
        sb.Append(p.AllowPhoto ? '1' : '0').Append('|');
        sb.Append(p.AllowVideo ? '1' : '0').Append('|');
        sb.Append(p.AllowVoice ? '1' : '0').Append('|');
        sb.Append(p.AllowOtherBinary ? '1' : '0').Append('|');
        sb.Append(p.MaxPhotoBytes).Append('|');
        sb.Append(p.MaxVideoBytes).Append('|');
        sb.Append(p.MaxVoiceBytes).Append('|');
        sb.Append(p.MaxOtherBinaryBytes).Append('\n');
        sb.Append(snapshot.SnapshotUtc.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (var m in snapshot.Members.OrderBy(x => GroupIds.Canonical(x.NetworkId), StringComparer.Ordinal))
        {
            sb.Append(GroupIds.Canonical(m.NetworkId)).Append('|');
            sb.Append(m.Fingerprint ?? "").Append('|');
            sb.Append(m.IsBot ? '1' : '0').Append('|');
            sb.Append(((byte)m.Role).ToString(CultureInfo.InvariantCulture)).Append('|');
            sb.Append(((byte)m.Status).ToString(CultureInfo.InvariantCulture)).Append('|');
            sb.Append(m.NickName ?? "").Append('|');
            sb.Append(m.AvatarId ?? "").Append('\n');
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    public static string ComputeHashHex(GroupActualStateSnapshot snapshot)
    {
        var bytes = CanonicalBytes(snapshot);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// Newcomer check: snapshot hash matches, and voter signatures cover quorum threshold
    /// using the same N rules as CR (§5), with voters as the "approving" set.
    /// </summary>
    public static bool TryValidateForApply(
        GroupActualStateSnapshot snapshot,
        IReadOnlySet<string> recentlyPingedHumanNetworkIds,
        string? initiatorNetworkIdForN,
        Func<string, byte[], byte[], bool> verifySignature,
        out string? rejectReason)
    {
        Require.NotNull(snapshot);
        Require.NotNull(recentlyPingedHumanNetworkIds);
        Require.NotNull(verifySignature);

        var expected = ComputeHashHex(snapshot);
        if (!string.Equals(expected, snapshot.SnapshotHashHex, StringComparison.OrdinalIgnoreCase))
        {
            rejectReason = "Snapshot hash mismatch.";
            return false;
        }

        var hashBytes = Encoding.UTF8.GetBytes(expected);
        var validVoters = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sig in snapshot.VoterSignatures)
        {
            var nid = GroupIds.Canonical(sig.VoterNetworkId);
            if (nid.Length == 0 || sig.Signature is not { Length: > 0 })
                continue;
            var member = snapshot.Members.FirstOrDefault(m => GroupIds.Equal(m.NetworkId, nid));
            if (member is not { Status: GroupMemberStatus.Active } || member.IsBot)
                continue;
            // Fingerprint material is advisory at DAL; crypto verify uses caller-supplied function.
            if (!verifySignature(nid, hashBytes, sig.Signature))
                continue;
            validVoters.Add(nid);
        }

        // Build a synthetic state for quorum N from snapshot members.
        var state = new GroupActualState
        {
            GroupId = snapshot.GroupId,
            UserId = 0,
            Name = snapshot.Name,
            OwnerNetworkId = snapshot.OwnerNetworkId,
            AttachmentPolicy = snapshot.AttachmentPolicy,
            Members = snapshot.Members.ToList()
        };

        var initiator = GroupIds.Canonical(initiatorNetworkIdForN);
        var denominator = GroupQuorum.BuildDenominator(state, initiator, recentlyPingedHumanNetworkIds);
        var n = denominator.Count;
        var required = GroupQuorum.RequiredApprovals(n);
        // Initiator (often owner) does not count toward snapshot quorum — §2 №33 / same as CR votes.
        // When N=0 (solo), required=0 — empty voter set is acceptable for bootstrap dumps.
        var approving = validVoters.Count(v =>
            initiator.Length == 0 || !GroupIds.Equal(v, initiator));
        if (approving < required)
        {
            rejectReason = $"Quorum signatures insufficient: have {approving}, need {required} (N={n}).";
            return false;
        }

        rejectReason = null;
        return true;
    }

    public static GroupActualState ToActualState(GroupActualStateSnapshot snapshot, int userId)
    {
        Require.NotNull(snapshot);
        return new GroupActualState
        {
            GroupId = snapshot.GroupId,
            UserId = userId,
            Name = snapshot.Name,
            Description = snapshot.Description,
            AvatarId = snapshot.AvatarId,
            Status = snapshot.Status,
            OwnerNetworkId = GroupIds.Canonical(snapshot.OwnerNetworkId),
            AttachmentPolicy = snapshot.AttachmentPolicy.Clone(),
            UpdatedUtcTicks = snapshot.SnapshotUtc.Ticks,
            Members = snapshot.Members.Select(m => new GroupMembership
            {
                GroupId = snapshot.GroupId,
                NetworkId = GroupIds.Canonical(m.NetworkId),
                Fingerprint = m.Fingerprint ?? "",
                PublicKeyMaterial = m.PublicKeyMaterial,
                NickName = m.NickName ?? "",
                AvatarId = m.AvatarId,
                IsBot = m.IsBot,
                Role = m.Role,
                Status = m.Status
            }).ToList()
        };
    }
}
