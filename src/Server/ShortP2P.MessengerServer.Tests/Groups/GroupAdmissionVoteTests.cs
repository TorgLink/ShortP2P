using ShortP2P.MessengerServer.Contracts.Dtos;
using ShortP2P.MessengerServer.Domain;
using ShortP2P.MessengerServer.Infrastructure.Groups;
using ShortP2P.MessengerServer.UseCases;
using ShortP2P.MessengerServer.UseCases.Messages;
using ShortP2P.MessengerServer.Tests.Fakes;

namespace ShortP2P.MessengerServer.Tests.Groups;

public class GroupAdmissionVoteTests
{
    [Fact]
    public async Task Quorum_N0_AutoAdmitsTarget()
    {
        var store = new InMemoryGroupAdmissionStore();
        await store.OpenQuorumAsync(new OpenGroupQuorumRequest
        {
            GroupId = "g1",
            CrId = "cr1",
            InitiatorNetworkId = "owner",
            TargetNetworkId = "newbie",
            EligibleVoterNetworkIds = [],
            CreatedUtc = DateTime.UtcNow
        });

        var admission = await store.GetAdmissionAsync("g1", "newbie");
        Assert.NotNull(admission);
        Assert.Equal(GroupAdmissionStatusDto.Active, admission!.Status);
    }

    [Fact]
    public async Task Quorum_N3_RequiresTwoApproves_ThenAdmits()
    {
        var store = new InMemoryGroupAdmissionStore();
        await store.OpenQuorumAsync(new OpenGroupQuorumRequest
        {
            GroupId = "g1",
            CrId = "cr2",
            InitiatorNetworkId = "owner",
            TargetNetworkId = "newbie",
            EligibleVoterNetworkIds = ["a", "b", "c"],
            CreatedUtc = DateTime.UtcNow
        });

        var mid = await store.SubmitVoteAsync(new SubmitGroupVoteRequest
        {
            GroupId = "g1",
            CrId = "cr2",
            VoterNetworkId = "a",
            Approve = true,
            EncryptedVoteBase64 = Convert.ToBase64String([1, 2, 3]),
            CreatedUtc = DateTime.UtcNow
        });
        Assert.False(mid.QuorumMet);

        var done = await store.SubmitVoteAsync(new SubmitGroupVoteRequest
        {
            GroupId = "g1",
            CrId = "cr2",
            VoterNetworkId = "b",
            Approve = true,
            EncryptedVoteBase64 = Convert.ToBase64String([4, 5, 6]),
            CreatedUtc = DateTime.UtcNow
        });
        Assert.True(done.QuorumMet);
        Assert.Equal(GroupAdmissionStatusDto.Active, done.TargetAdmission);
    }

    [Fact]
    public async Task SendMessage_WithGroupId_RejectsNonActiveSrc()
    {
        var h = new TestHarness();
        var store = new InMemoryGroupAdmissionStore();
        var send = new SendMessageUseCase(
            h.Stores.MessagesRepo, h.Stores.MessageCache, h.CacheOptions, h.Fanout, h.InboxWait, store);

        var ex = await Assert.ThrowsAsync<UseCaseException>(() =>
            send.ExecuteAsync(new SendMessageCommand(new Message
            {
                MessageId = "m-g",
                SrcNetworkId = "stranger",
                TgtNetworkId = "bob",
                CreatedUtc = TestHarness.T0,
                UpdatedUtc = TestHarness.T0,
                EncryptedDataBase64 = "Y2lwaGVy",
                GroupId = "g1"
            })));
        Assert.Equal("Forbidden", ex.Code);
    }

    [Fact]
    public async Task SendMessage_WithGroupId_AllowsActiveSrc()
    {
        var h = new TestHarness();
        var store = new InMemoryGroupAdmissionStore();
        await store.UpsertAdmissionAsync("g1", "alice", GroupAdmissionStatusDto.Active, "Owner");
        await h.Stores.StatusesRepo.UpsertAsync(new ClientStatuses
        {
            NetworkId = "bob",
            DeviceId = TestIds.DeviceB,
            Status = ClientOnlineStatus.Online,
            CreatedAtUtc = TestHarness.T0
        });

        var send = new SendMessageUseCase(
            h.Stores.MessagesRepo, h.Stores.MessageCache, h.CacheOptions, h.Fanout, h.InboxWait, store);

        await send.ExecuteAsync(new SendMessageCommand(new Message
        {
            MessageId = "m-ok",
            SrcNetworkId = "alice",
            TgtNetworkId = "bob",
            CreatedUtc = TestHarness.T0,
            UpdatedUtc = TestHarness.T0,
            EncryptedDataBase64 = "Y2lwaGVy",
            GroupId = "g1"
        }));

        Assert.True(h.Stores.Messages.ContainsKey("m-ok"));
    }

    [Fact]
    public async Task EncryptedVote_IsStoredAndTalliedWithoutDecrypt()
    {
        var store = new InMemoryGroupAdmissionStore();
        await store.OpenQuorumAsync(new OpenGroupQuorumRequest
        {
            GroupId = "g1",
            CrId = "cr3",
            InitiatorNetworkId = "owner",
            TargetNetworkId = "newbie",
            EligibleVoterNetworkIds = ["only"],
            CreatedUtc = DateTime.UtcNow
        });

        var cipher = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("sealed-vote-body"));
        var status = await store.SubmitVoteAsync(new SubmitGroupVoteRequest
        {
            GroupId = "g1",
            CrId = "cr3",
            VoterNetworkId = "only",
            Approve = true,
            EncryptedVoteBase64 = cipher,
            CreatedUtc = DateTime.UtcNow
        });

        Assert.True(status.QuorumMet);
        Assert.Equal(1, status.ApproveVotes);
    }

    [Fact]
    public async Task DeleteMessageQuorum_UsesVotesWithoutCreatingAdmission()
    {
        var store = new InMemoryGroupAdmissionStore();
        await store.OpenQuorumAsync(new OpenGroupQuorumRequest
        {
            GroupId = "g1",
            CrId = "delete-1",
            InitiatorNetworkId = "owner",
            ChangeType = "DeleteMessage",
            EligibleVoterNetworkIds = ["a", "b", "c"],
            CreatedUtc = DateTime.UtcNow
        });

        var first = await store.SubmitVoteAsync(new SubmitGroupVoteRequest
        {
            GroupId = "g1",
            CrId = "delete-1",
            VoterNetworkId = "a",
            Approve = true,
            EncryptedVoteBase64 = Convert.ToBase64String([1, 2, 3]),
            CreatedUtc = DateTime.UtcNow
        });
        Assert.False(first.QuorumMet);

        var second = await store.SubmitVoteAsync(new SubmitGroupVoteRequest
        {
            GroupId = "g1",
            CrId = "delete-1",
            VoterNetworkId = "b",
            Approve = true,
            EncryptedVoteBase64 = Convert.ToBase64String([4, 5, 6]),
            CreatedUtc = DateTime.UtcNow
        });

        Assert.True(second.QuorumMet);
        Assert.Null(second.TargetNetworkId);
        Assert.Null(second.TargetAdmission);
        Assert.Null(await store.GetAdmissionAsync("g1", ""));
    }

    [Theory]
    [InlineData("BanMember", "target-1")]
    [InlineData("UnbanMember", "target-2")]
    [InlineData("SetAttachmentPolicy", null)]
    [InlineData("AddMember", "target-3")]
    public async Task AdditionalDeviceActions_UseQuorumWithoutCreatingAdmission(
        string changeType,
        string? targetNetworkId)
    {
        var store = new InMemoryGroupAdmissionStore();
        await store.OpenQuorumAsync(new OpenGroupQuorumRequest
        {
            GroupId = "g1",
            CrId = "action-" + changeType,
            InitiatorNetworkId = "owner",
            ChangeType = changeType,
            TargetNetworkId = targetNetworkId,
            EligibleVoterNetworkIds = [],
            CreatedUtc = DateTime.UtcNow
        });

        var status = await store.GetQuorumStatusAsync("g1", "action-" + changeType);
        Assert.NotNull(status);
        Assert.True(status!.QuorumMet);
        Assert.Null(status.TargetAdmission);
        if (!string.IsNullOrWhiteSpace(targetNetworkId))
            Assert.Null(await store.GetAdmissionAsync("g1", targetNetworkId));
    }
}
