using ShortP2P.Client.ChatMedia;
using ShortP2P.Client.Services;

namespace ShortP2P.Client.Groups.Transport;

/// <summary>
/// TRL-73 entry: GroupSession network façade over fan-out planner + channel policy + catch-up order.
/// Extends the 1:1 <see cref="ChatP2PSession"/> / <see cref="ChatDeliveryPath"/> patterns without owning
/// Actual State SQLite schema or server TTL endpoints.
/// </summary>
public sealed class GroupSession
{
    private readonly GroupCrDeliveryReceiptTracker _crReceipts = new();
    private readonly GroupSenderKeyDistributionPlanner _senderKeys = new();

    public GroupSession(Guid groupId, string localNetworkIdShort)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localNetworkIdShort);
        GroupId = groupId;
        LocalNetworkIdShort = localNetworkIdShort;
    }

    public Guid GroupId { get; }
    public string LocalNetworkIdShort { get; }

    public GroupCrDeliveryReceiptTracker CrDeliveryReceipts => _crReceipts;
    public GroupSenderKeyDistributionPlanner SenderKeys => _senderKeys;

    /// <summary>Who to send to for one logical payload id (§13.4 / §2 #38 multi-target).</summary>
    public GroupFanOutPlan PlanFanOut(
        Guid logicalPayloadId,
        GroupPayloadKind kind,
        IEnumerable<GroupMemberTransportSnapshot> members,
        bool serverGloballyAvailable,
        ChatDeliveryPath senderPath = ChatDeliveryPath.Auto,
        int payloadCharCount = 0,
        int payloadByteCount = 0,
        ChatWireMessage? framedWire = null) =>
        GroupFanOutPlanner.Plan(
            logicalPayloadId,
            kind,
            LocalNetworkIdShort,
            members,
            serverGloballyAvailable,
            senderPath,
            payloadCharCount,
            payloadByteCount,
            framedWire);

    /// <summary>Inbound catch-up channel order for Actual State or Ephemeral feed (TRL-75).</summary>
    public IReadOnlyList<GroupTransportChannel> CatchUpChannels(
        GroupRetentionClass feedClass,
        bool serverAvailable,
        ChatDeliveryPath senderOutgoingPath) =>
        GroupCatchUpOrder.ForInbound(feedClass, serverAvailable, senderOutgoingPath);

    /// <summary>TRL-77: record first CR delivery receipt only.</summary>
    public bool TryRecordCrDeliveryReceipt(GroupCrDeliveryReceipt receipt)
    {
        if (receipt.GroupId != GroupId)
            return false;
        return _crReceipts.TryRecordFirst(receipt);
    }

    /// <summary>TRL-76: process LeaveNotice TECH after signature verify.</summary>
    public GroupLeaveNoticeVerifyResult ProcessLeaveNotice(
        GroupLeaveNoticeEnvelope notice,
        IGroupLeaveNoticeVerifier verifier,
        IGroupLeaveNoticeApplier applier)
    {
        if (notice.GroupId != GroupId)
            return GroupLeaveNoticeVerifyResult.UnknownGroup;

        return GroupLeaveNoticeHandler.ProcessInbound(notice, verifier, applier, _senderKeys);
    }

    /// <summary>TRL-78: after local Exclude/Ban apply — auto re-share own sender key.</summary>
    public void OnLocalMembershipCut(string removedNetworkIdShort, GroupSenderKeyReshareTrigger trigger) =>
        GroupSenderKeyDistributionPlanner.NotifyMembershipCut(
            _senderKeys, GroupId, removedNetworkIdShort, trigger);
}
