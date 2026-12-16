using ShortP2P.Client.Data;
using ShortP2P.Client.Groups.Engine;
using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Persistence;
using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Tests.Groups;

public class GroupChangeApplyEngineTests : IDisposable
{
    private readonly string _dbPath;
    private readonly AppDatabase _db;
    private readonly GroupActualStateRepository _actual;
    private readonly GroupChangeRequestStore _crs;
    private readonly GroupPingActivityStore _pings;
    private readonly GroupSenderKeyringRepository _keys;
    private readonly GroupChangeApplyEngine _engine;

    public GroupChangeApplyEngineTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), "shortp2p-groups-" + Guid.NewGuid().ToString("N") + ".db");
        _db = new AppDatabase(_dbPath);
        _actual = new GroupActualStateRepository(_db);
        _crs = new GroupChangeRequestStore(_db);
        _pings = new GroupPingActivityStore(_db);
        _keys = new GroupSenderKeyringRepository(_db);
        _engine = new GroupChangeApplyEngine(_actual, _crs, _pings, _keys);
    }

    public void Dispose()
    {
        try
        {
            if (File.Exists(_dbPath))
                File.Delete(_dbPath);
        }
        catch
        {
            // ignore
        }
    }

    [Fact]
    public async Task CreateGroup_sets_single_Owner()
    {
        var gid = Guid.NewGuid();
        var state = await _engine.CreateGroupAsync(1, gid, "owner1", "fp-owner", "Test");
        Assert.Equal("Test", state.Name);
        Assert.Equal(GroupRole.Owner, state.Members.Single().Role);
        Assert.Equal(GroupMemberStatus.Active, state.Members.Single().Status);
    }

    [Fact]
    public async Task Solo_owner_SetName_applies_with_N0()
    {
        var gid = Guid.NewGuid();
        await _engine.CreateGroupAsync(1, gid, "owner1", "fp", "Old");
        var now = DateTime.UtcNow;
        var result = await _engine.IngestChangeRequestAsync(1, new GroupChangeRequest
        {
            ChangeRequestId = Guid.NewGuid(),
            GroupId = gid,
            ChangeType = GroupChangeType.SetName,
            InitiatorNetworkId = "owner1",
            ChangeData = new GroupChangeData { Name = "New" },
            CreateUtc = now
        }, now);

        Assert.Equal(GroupApplyOutcome.Applied, result.Outcome);
        var state = await _actual.GetAsync(1, gid);
        Assert.Equal("New", state!.Name);
    }

    [Fact]
    public async Task Ban_is_sticky_across_Leave_and_Approve()
    {
        var gid = Guid.NewGuid();
        await _engine.CreateGroupAsync(1, gid, "owner1", "fp", "G");
        var now = DateTime.UtcNow;

        // Add member Alice with N=0 (still solo denominator after add? After add Alice exists but
        // without ping N still 0 if Alice not pinged — initiator excluded, Alice not pinged → N=0).
        await _engine.IngestChangeRequestAsync(1, new GroupChangeRequest
        {
            ChangeRequestId = Guid.NewGuid(),
            GroupId = gid,
            ChangeType = GroupChangeType.AddMember,
            InitiatorNetworkId = "owner1",
            ChangeData = new GroupChangeData
            {
                TargetNetworkId = "alice",
                TargetFingerprint = "fp-a"
            },
            CreateUtc = now
        }, now);

        var ban = await _engine.IngestChangeRequestAsync(1, new GroupChangeRequest
        {
            ChangeRequestId = Guid.NewGuid(),
            GroupId = gid,
            ChangeType = GroupChangeType.BanMember,
            InitiatorNetworkId = "owner1",
            ChangeData = new GroupChangeData
            {
                TargetNetworkId = "alice",
                BanReason = BanReasonCode.Spam
            },
            CreateUtc = now
        }, now);
        Assert.Equal(GroupApplyOutcome.Applied, ban.Outcome);

        var leave = await _engine.ApplyLeaveNoticeAsync(1, new LeaveNotice
        {
            NoticeId = Guid.NewGuid(),
            GroupId = gid,
            NetworkId = "alice",
            TimestampUtc = now
        });
        Assert.Equal(GroupApplyOutcome.Applied, leave.Outcome);

        var afterLeave = await _actual.GetAsync(1, gid);
        var alice = afterLeave!.Members.Single(m => m.NetworkId == "alice");
        Assert.Equal(GroupMemberStatus.Left, alice.Status);
        // Role preserved for history
        Assert.Equal(GroupRole.Member, alice.Role);

        var sticky = await _actual.FindStickyBanAsync(1, gid, "alice");
        Assert.NotNull(sticky);

        var rejoin = await _engine.IngestChangeRequestAsync(1, new GroupChangeRequest
        {
            ChangeRequestId = Guid.NewGuid(),
            GroupId = gid,
            ChangeType = GroupChangeType.ApproveMember,
            InitiatorNetworkId = "owner1",
            ChangeData = new GroupChangeData
            {
                TargetNetworkId = "alice",
                TargetFingerprint = "fp-a",
                JoinRequestId = Guid.NewGuid()
            },
            CreateUtc = now
        }, now);
        Assert.Equal(GroupApplyOutcome.Applied, rejoin.Outcome);

        var afterRejoin = await _actual.GetAsync(1, gid);
        alice = afterRejoin!.Members.Single(m => m.NetworkId == "alice");
        Assert.Equal(GroupMemberStatus.Banned, alice.Status);
        Assert.Equal(GroupRole.Member, alice.Role);
    }

    [Fact]
    public async Task Owner_Leave_without_ChangeOwner_rejected()
    {
        var gid = Guid.NewGuid();
        await _engine.CreateGroupAsync(1, gid, "owner1", "fp", "G");
        var result = await _engine.ApplyLeaveNoticeAsync(1, new LeaveNotice
        {
            NoticeId = Guid.NewGuid(),
            GroupId = gid,
            NetworkId = "owner1",
            TimestampUtc = DateTime.UtcNow
        });
        Assert.Equal(GroupApplyOutcome.Rejected, result.Outcome);
    }

    [Fact]
    public async Task ChangeOwner_previous_becomes_Member()
    {
        var gid = Guid.NewGuid();
        await _engine.CreateGroupAsync(1, gid, "owner1", "fp", "G");
        var now = DateTime.UtcNow;
        await _engine.IngestChangeRequestAsync(1, new GroupChangeRequest
        {
            ChangeRequestId = Guid.NewGuid(),
            GroupId = gid,
            ChangeType = GroupChangeType.AddMember,
            InitiatorNetworkId = "owner1",
            ChangeData = new GroupChangeData { TargetNetworkId = "bob", TargetFingerprint = "fp-b" },
            CreateUtc = now
        }, now);

        var result = await _engine.IngestChangeRequestAsync(1, new GroupChangeRequest
        {
            ChangeRequestId = Guid.NewGuid(),
            GroupId = gid,
            ChangeType = GroupChangeType.ChangeOwner,
            InitiatorNetworkId = "owner1",
            ChangeData = new GroupChangeData { TargetNetworkId = "bob" },
            CreateUtc = now
        }, now);

        Assert.Equal(GroupApplyOutcome.Applied, result.Outcome);
        var state = await _actual.GetAsync(1, gid);
        Assert.Equal("bob", state!.OwnerNetworkId);
        Assert.Equal(GroupRole.Owner, state.Members.Single(m => m.NetworkId == "bob").Role);
        Assert.Equal(GroupRole.Member, state.Members.Single(m => m.NetworkId == "owner1").Role);
    }

    [Fact]
    public async Task Bot_cannot_be_Admin()
    {
        var gid = Guid.NewGuid();
        await _engine.CreateGroupAsync(1, gid, "owner1", "fp", "G");
        var now = DateTime.UtcNow;
        await _engine.IngestChangeRequestAsync(1, new GroupChangeRequest
        {
            ChangeRequestId = Guid.NewGuid(),
            GroupId = gid,
            ChangeType = GroupChangeType.AddMember,
            InitiatorNetworkId = "owner1",
            ChangeData = new GroupChangeData
            {
                TargetNetworkId = "bot1",
                TargetFingerprint = "fp-bot",
                TargetIsBot = true
            },
            CreateUtc = now
        }, now);

        var result = await _engine.IngestChangeRequestAsync(1, new GroupChangeRequest
        {
            ChangeRequestId = Guid.NewGuid(),
            GroupId = gid,
            ChangeType = GroupChangeType.AddAdmin,
            InitiatorNetworkId = "owner1",
            ChangeData = new GroupChangeData { TargetNetworkId = "bot1" },
            CreateUtc = now
        }, now);

        Assert.Equal(GroupApplyOutcome.Rejected, result.Outcome);
    }

    [Fact]
    public async Task Cr_expires_after_24h()
    {
        var gid = Guid.NewGuid();
        await _engine.CreateGroupAsync(1, gid, "owner1", "fp", "G");
        var created = DateTime.UtcNow.AddHours(-(GroupTiming.ActivityAndCrTimeoutHours + 1));
        var result = await _engine.IngestChangeRequestAsync(1, new GroupChangeRequest
        {
            ChangeRequestId = Guid.NewGuid(),
            GroupId = gid,
            ChangeType = GroupChangeType.SetName,
            InitiatorNetworkId = "owner1",
            ChangeData = new GroupChangeData { Name = "X" },
            CreateUtc = created
        }, DateTime.UtcNow);

        Assert.Equal(GroupApplyOutcome.Expired, result.Outcome);
    }

    [Fact]
    public async Task Sender_keyring_roundtrip()
    {
        var gid = Guid.NewGuid();
        await _keys.UpsertAsync(new ShortP2P.Client.Groups.Data.GroupSenderKeyEntity
        {
            UserId = 1,
            GroupId = gid.ToString("D"),
            SenderNetworkId = "owner1",
            IsSelf = true,
            Generation = 1,
            SenderKeyId = Guid.NewGuid().ToString("D"),
            ChainKey = [1, 2, 3, 4],
            ChainIndex = 0
        });

        var self = await _keys.GetSelfAsync(1, gid);
        Assert.NotNull(self);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, self!.ChainKey);
    }
}
