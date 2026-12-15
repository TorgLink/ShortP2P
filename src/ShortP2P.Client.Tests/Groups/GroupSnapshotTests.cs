using System.Text;
using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Snapshot;
using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Tests.Groups;

public class GroupSnapshotTests
{
    [Fact]
    public void Dump_hash_is_stable_for_same_state()
    {
        var state = SampleState();
        var a = GroupActualStateSnapshotCodec.BuildDump(state, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var b = GroupActualStateSnapshotCodec.BuildDump(state, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(a.SnapshotHashHex, b.SnapshotHashHex);
        Assert.Equal(2, a.Members.Count);
    }

    [Fact]
    public void Owner_only_signature_insufficient_when_N_ge_1()
    {
        var state = SampleState();
        var snap = GroupActualStateSnapshotCodec.BuildDump(state, DateTime.UtcNow);
        var hashBytes = Encoding.UTF8.GetBytes(snap.SnapshotHashHex);
        snap.VoterSignatures.Add(new GroupSnapshotVoterSignature
        {
            VoterNetworkId = "owner",
            Signature = [9]
        });

        var pinged = new HashSet<string>(StringComparer.Ordinal) { "alice" };
        var ok = GroupActualStateSnapshotCodec.TryValidateForApply(
            snap,
            pinged,
            initiatorNetworkIdForN: "owner",
            verifySignature: (_, _, sig) => sig.Length > 0,
            out var reason);

        Assert.False(ok);
        Assert.Contains("insufficient", reason, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(hashBytes);
    }

    [Fact]
    public void Quorum_voter_collection_accepts_snapshot()
    {
        var state = SampleState();
        var snap = GroupActualStateSnapshotCodec.BuildDump(state, DateTime.UtcNow);
        snap.VoterSignatures.Add(new GroupSnapshotVoterSignature
        {
            VoterNetworkId = "alice",
            Signature = [1]
        });

        var pinged = new HashSet<string>(StringComparer.Ordinal) { "alice" };
        var ok = GroupActualStateSnapshotCodec.TryValidateForApply(
            snap,
            pinged,
            initiatorNetworkIdForN: "owner",
            verifySignature: (_, _, _) => true,
            out var reason);

        Assert.True(ok, reason);
    }

    private static GroupActualState SampleState()
    {
        var gid = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        return new GroupActualState
        {
            GroupId = gid,
            UserId = 1,
            Name = "Snap",
            OwnerNetworkId = "owner",
            AttachmentPolicy = AttachmentPolicy.CreateDefault(),
            Members =
            [
                new GroupMembership
                {
                    GroupId = gid,
                    NetworkId = "owner",
                    Fingerprint = "fp-o",
                    Role = GroupRole.Owner,
                    Status = GroupMemberStatus.Active
                },
                new GroupMembership
                {
                    GroupId = gid,
                    NetworkId = "alice",
                    Fingerprint = "fp-a",
                    Role = GroupRole.Member,
                    Status = GroupMemberStatus.Active
                }
            ]
        };
    }
}
