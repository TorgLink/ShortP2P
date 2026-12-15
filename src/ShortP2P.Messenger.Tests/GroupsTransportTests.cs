using ShortP2P.Client.ChatMedia;
using ShortP2P.Client.Groups.Transport;
using ShortP2P.Client.Services;

namespace ShortP2P.Messenger.Tests;

public class GroupsTransportTests
{
    private static GroupMemberTransportSnapshot Active(
        string id,
        bool server = true,
        bool udp = false,
        bool bt = false,
        string? meshId = null) =>
        new(id, GroupMemberTransportStatus.Active, IsBot: false, server, udp, bt, meshId);

    [Fact]
    public void FanOutPlanner_ServerPath_UsesSingleMultiTargetPut()
    {
        var members = new[]
        {
            Active("alice", server: true),
            Active("bob", server: true),
            Active("carol", server: false, udp: true)
        };

        var plan = GroupFanOutPlanner.Plan(
            Guid.NewGuid(),
            GroupPayloadKind.MsgShortText,
            localNetworkIdShort: "me",
            members,
            serverGloballyAvailable: true,
            payloadCharCount: 40);

        Assert.NotNull(plan.ServerPut);
        Assert.Equal(2, plan.ServerPut!.TargetNetworkIds.Count);
        Assert.Contains("alice", plan.ServerPut.TargetNetworkIds);
        Assert.Contains("bob", plan.ServerPut.TargetNetworkIds);
        Assert.Single(plan.UdpSends);
        Assert.Equal("carol", plan.UdpSends[0].NetworkIdShort);
        Assert.Empty(plan.MeshUnicasts);
    }

    [Fact]
    public void FanOutPlanner_Mesh_UnicastOnly_NoBroadcastWithoutMeshId()
    {
        var members = new[]
        {
            Active("mesh-peer", server: false, meshId: "!abc123"),
            Active("no-mesh", server: false)
        };

        var plan = GroupFanOutPlanner.Plan(
            Guid.NewGuid(),
            GroupPayloadKind.MsgShortText,
            "me",
            members,
            serverGloballyAvailable: false,
            senderPath: ChatDeliveryPath.Mesh,
            payloadCharCount: 20);

        Assert.Null(plan.ServerPut);
        Assert.Single(plan.MeshUnicasts);
        Assert.Equal("!abc123", plan.MeshUnicasts[0].MeshId);
        Assert.Contains(plan.Rejected, r => r.NetworkIdShort == "no-mesh");
    }

    [Fact]
    public void FanOutPlanner_SkipsSelfAndNonActive()
    {
        var members = new[]
        {
            Active("me"),
            Active("alice"),
            new GroupMemberTransportSnapshot("banned", GroupMemberTransportStatus.Banned, false, true, false,
                false, null),
            new GroupMemberTransportSnapshot("left", GroupMemberTransportStatus.Left, false, true, false, false,
                null)
        };

        var plan = GroupFanOutPlanner.Plan(Guid.NewGuid(), GroupPayloadKind.CrCompact, "me", members, true,
            payloadCharCount: 80);

        Assert.NotNull(plan.ServerPut);
        Assert.Equal(new[] { "alice" }, plan.ServerPut!.TargetNetworkIds);
        Assert.Equal(2, plan.Rejected.Count);
    }

    [Fact]
    public void ChannelPolicy_Meshtastic_BansBinaryAndLongText()
    {
        Assert.False(GroupChannelPolicy.Evaluate(GroupPayloadKind.MsgBinaryBody, GroupTransportChannel.LoRa)
            .IsAllowed);
        Assert.False(GroupChannelPolicy.Evaluate(GroupPayloadKind.TechSenderKeyDistribution,
            GroupTransportChannel.LoRa).IsAllowed);
        Assert.False(GroupChannelPolicy.Evaluate(GroupPayloadKind.MsgLongOrCompressedText,
            GroupTransportChannel.LoRa).IsAllowed);
        Assert.True(GroupChannelPolicy.Evaluate(GroupPayloadKind.MsgShortText, GroupTransportChannel.LoRa,
            payloadCharCount: 100).IsAllowed);
        Assert.False(GroupChannelPolicy.Evaluate(GroupPayloadKind.MsgShortText, GroupTransportChannel.LoRa,
            payloadCharCount: GroupChannelPolicy.MaxMeshtasticMessageChars + 1).IsAllowed);
        Assert.True(GroupChannelPolicy.Evaluate(GroupPayloadKind.TechLeaveNotice, GroupTransportChannel.LoRa,
            payloadCharCount: 64).IsAllowed);
        Assert.False(GroupChannelPolicy.Evaluate(GroupPayloadKind.TechCrDeliveryReceipt,
            GroupTransportChannel.LoRa).IsAllowed);
    }

    [Fact]
    public void ChannelPolicy_UsesChatWireMeshtasticBan()
    {
        var image = new ChatWireImage("image/jpeg", [1, 2, 3]);
        Assert.True(ChatWireCodec.IsForbiddenOnMeshtastic(image));
        Assert.False(GroupChannelPolicy.Evaluate(GroupPayloadKind.MsgBinaryBody, GroupTransportChannel.LoRa,
            framedWire: image).IsAllowed);
    }

    [Fact]
    public void CatchUpOrder_ServerFirst_EvenOnManualMeshOutgoing()
    {
        var order = GroupCatchUpOrder.ForInbound(
            GroupRetentionClass.Ephemeral,
            serverAvailable: true,
            senderOutgoingPath: ChatDeliveryPath.Mesh);

        Assert.Equal(
            new[]
            {
                GroupTransportChannel.Server,
                GroupTransportChannel.Udp,
                GroupTransportChannel.Bluetooth,
                GroupTransportChannel.LoRa
            },
            order);

        var stateOrder = GroupCatchUpOrder.ForInbound(
            GroupRetentionClass.State,
            serverAvailable: true,
            ChatDeliveryPath.Auto);
        Assert.Equal(GroupTransportChannel.Server, stateOrder[0]);

        var noServer = GroupCatchUpOrder.ForInbound(GroupRetentionClass.State, serverAvailable: false,
            ChatDeliveryPath.Auto);
        Assert.Equal(GroupTransportChannel.Udp, noServer[0]);
        Assert.DoesNotContain(GroupTransportChannel.Server, noServer);

        Assert.Equal(GroupTransportChannel.Udp,
            GroupCatchUpOrder.NextAfter(GroupTransportChannel.Server, GroupCatchUpOrder.Channels));
    }

    [Fact]
    public void LeaveNotice_OnVerify_MarksLeft_AndTriggersReshare()
    {
        var groupId = Guid.NewGuid();
        var session = new GroupSession(groupId, "me");
        var notice = new GroupLeaveNoticeEnvelope(groupId, "leavers", DateTimeOffset.UtcNow, [1, 2, 3]);

        var result = session.ProcessLeaveNotice(
            notice,
            verifier: new AlwaysOkVerifier(),
            applier: new RecordingApplier());

        Assert.Equal(GroupLeaveNoticeVerifyResult.Accepted, result);
        Assert.True(session.SenderKeys.TryDequeuePending(out var g, out var removed, out var trigger));
        Assert.Equal(groupId, g);
        Assert.Equal("leavers", removed);
        Assert.Equal(GroupSenderKeyReshareTrigger.LeaveNotice, trigger);
    }

    [Fact]
    public void LeaveNotice_OwnerReject_DoesNotReshare()
    {
        var groupId = Guid.NewGuid();
        var planner = new GroupSenderKeyDistributionPlanner();
        var notice = new GroupLeaveNoticeEnvelope(groupId, "owner", DateTimeOffset.UtcNow, [9]);

        var result = GroupLeaveNoticeHandler.ProcessInbound(
            notice,
            new AlwaysOkVerifier(),
            new OwnerRejectApplier(),
            planner);

        Assert.Equal(GroupLeaveNoticeVerifyResult.RejectOwnerWithoutChangeOwner, result);
        Assert.False(planner.TryDequeuePending(out _, out _, out _));
    }

    [Fact]
    public void CrDeliveryReceipt_ExactlyOne_FirstWins()
    {
        var session = new GroupSession(Guid.NewGuid(), "me");
        var crId = Guid.NewGuid();
        var first = new GroupCrDeliveryReceipt(crId, session.GroupId, GroupCrReceiptSource.FirstAcceptingNode,
            "peer-a", DateTimeOffset.UtcNow);
        var second = new GroupCrDeliveryReceipt(crId, session.GroupId, GroupCrReceiptSource.AnyAvailableServer,
            null, DateTimeOffset.UtcNow);

        Assert.True(session.TryRecordCrDeliveryReceipt(first));
        Assert.False(session.TryRecordCrDeliveryReceipt(second));
        Assert.True(session.CrDeliveryReceipts.TryGet(crId, out var stored));
        Assert.Equal(GroupCrReceiptSource.FirstAcceptingNode, stored!.Source);
        Assert.Equal("peer-a", stored.FromNetworkIdShort);
        Assert.True(session.CrDeliveryReceipts.HasSingleReceipt(crId));
    }

    [Fact]
    public void SenderKey_AutoReshare_PlansServerMultiTarget_ExcludesRemoved()
    {
        var members = new[]
        {
            Active("alice"),
            Active("bob"),
            Active("gone")
        };

        var plan = GroupSenderKeyDistributionPlanner.PlanReshareFanOut(
            Guid.NewGuid(),
            newGeneration: 2,
            localNetworkIdShort: "me",
            members,
            serverGloballyAvailable: true,
            excludeNetworkIdShort: "gone");

        Assert.Equal(GroupPayloadKind.TechSenderKeyDistribution, plan.Kind);
        Assert.Equal(GroupRetentionClass.State, plan.RetentionClass);
        Assert.NotNull(plan.ServerPut);
        Assert.DoesNotContain("gone", plan.ServerPut!.TargetNetworkIds);
        Assert.Contains("alice", plan.ServerPut.TargetNetworkIds);
        Assert.Contains("bob", plan.ServerPut.TargetNetworkIds);
        Assert.Empty(plan.MeshUnicasts); // full distribution MUST NOT on LoRa
    }

    [Fact]
    public void SenderKey_ExcludeBanLeave_EnqueueTriggers()
    {
        var session = new GroupSession(Guid.NewGuid(), "me");
        session.OnLocalMembershipCut("x", GroupSenderKeyReshareTrigger.ExcludeMember);
        session.OnLocalMembershipCut("y", GroupSenderKeyReshareTrigger.BanMember);

        Assert.True(session.SenderKeys.TryDequeuePending(out _, out var a, out var t1));
        Assert.Equal("x", a);
        Assert.Equal(GroupSenderKeyReshareTrigger.ExcludeMember, t1);
        Assert.True(session.SenderKeys.TryDequeuePending(out _, out var b, out var t2));
        Assert.Equal("y", b);
        Assert.Equal(GroupSenderKeyReshareTrigger.BanMember, t2);
    }

    [Fact]
    public void RetentionClass_Defaults_MatchPlanes()
    {
        Assert.Equal(GroupRetentionClass.Ephemeral,
            GroupChannelPolicy.DefaultRetentionClass(GroupPayloadKind.MsgShortText));
        Assert.Equal(GroupRetentionClass.State,
            GroupChannelPolicy.DefaultRetentionClass(GroupPayloadKind.TechLeaveNotice));
        Assert.Equal(GroupRetentionClass.State,
            GroupChannelPolicy.DefaultRetentionClass(GroupPayloadKind.TechSenderKeyDistribution));
        Assert.Equal(GroupRetentionClass.State,
            GroupChannelPolicy.DefaultRetentionClass(GroupPayloadKind.CrCompact));
    }

    private sealed class AlwaysOkVerifier : IGroupLeaveNoticeVerifier
    {
        public bool VerifySignature(GroupLeaveNoticeEnvelope notice) => true;
    }

    private sealed class RecordingApplier : IGroupLeaveNoticeApplier
    {
        public GroupLeaveNoticeVerifyResult TryMarkLeft(Guid groupId, string leavingNetworkIdShort) =>
            GroupLeaveNoticeVerifyResult.Accepted;
    }

    private sealed class OwnerRejectApplier : IGroupLeaveNoticeApplier
    {
        public GroupLeaveNoticeVerifyResult TryMarkLeft(Guid groupId, string leavingNetworkIdShort) =>
            GroupLeaveNoticeVerifyResult.RejectOwnerWithoutChangeOwner;
    }
}
