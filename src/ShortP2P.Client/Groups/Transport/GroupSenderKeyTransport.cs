using ShortP2P.Client.Services;

namespace ShortP2P.Client.Groups.Transport;

/// <summary>Why local node must re-share its own chain key.</summary>
public enum GroupSenderKeyReshareTrigger : byte
{
    ExcludeMember = 1,
    BanMember = 2,
    LeaveNotice = 3,
    /// <summary>Optional manual rotation (compromise without Exclude); not required for auto path.</summary>
    Manual = 4
}

/// <summary>
/// Thin transport DTO for a sender-key distribution frame.
/// TODO(data-layer/crypto): real chain key bytes + sealing to recipient pubkey live with data/crypto agents.
/// </summary>
public sealed record GroupSenderKeyDistributionFrame(
    Guid GroupId,
    string SenderNetworkIdShort,
    uint Generation,
    /// <summary>Opaque sealed material for one recipient (or placeholder until crypto wires).</summary>
    byte[] SealedMaterial,
    GroupRetentionClass RetentionClass = GroupRetentionClass.State);

/// <summary>Coordinates auto re-share after Exclude / Ban / LeaveNotice.</summary>
public interface IGroupSenderKeyReshareCoordinator
{
    void OnMemberRemoved(Guid groupId, string removedNetworkIdShort, GroupSenderKeyReshareTrigger trigger);
}

/// <summary>
/// Plans distribution targets and auto re-share of *own* chain key after membership cut.
/// Does not rotate anyone else's key (no forced CR). Mesh: no radio-broadcast of keys.
/// </summary>
public sealed class GroupSenderKeyDistributionPlanner : IGroupSenderKeyReshareCoordinator
{
    /// <summary>Planning estimate for TECH sender-key distribution ciphertext (~256 B).</summary>
    public const int EstimatedDistributionPayloadBytes = 256;

    private readonly List<(Guid GroupId, string RemovedNetworkId, GroupSenderKeyReshareTrigger Trigger)> _pending =
        new();

    public IReadOnlyList<(Guid GroupId, string RemovedNetworkId, GroupSenderKeyReshareTrigger Trigger)>
        PendingReshares
    {
        get
        {
            lock (_pending)
                return _pending.ToArray();
        }
    }

    public void OnMemberRemoved(Guid groupId, string removedNetworkIdShort, GroupSenderKeyReshareTrigger trigger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(removedNetworkIdShort);
        if (trigger is not (GroupSenderKeyReshareTrigger.ExcludeMember
            or GroupSenderKeyReshareTrigger.BanMember
            or GroupSenderKeyReshareTrigger.LeaveNotice
            or GroupSenderKeyReshareTrigger.Manual))
            throw new ArgumentOutOfRangeException(nameof(trigger));

        lock (_pending)
            _pending.Add((groupId, removedNetworkIdShort, trigger));
    }

    public bool TryDequeuePending(
        out Guid groupId,
        out string removedNetworkIdShort,
        out GroupSenderKeyReshareTrigger trigger)
    {
        lock (_pending)
        {
            if (_pending.Count == 0)
            {
                groupId = default;
                removedNetworkIdShort = "";
                trigger = default;
                return false;
            }

            var item = _pending[0];
            _pending.RemoveAt(0);
            groupId = item.GroupId;
            removedNetworkIdShort = item.RemovedNetworkId;
            trigger = item.Trigger;
            return true;
        }
    }

    /// <summary>
    /// Remaining Active members (except local and removed) receive a new generation distribution.
    /// Prefer Server/UDP via <see cref="GroupFanOutPlanner"/>; LoRa MUST NOT carry full distribution.
    /// </summary>
#pragma warning disable IDE0060 // Reserved for future reseal/generation tagging at plan time
    public static GroupFanOutPlan PlanReshareFanOut(
        Guid groupId,
        uint newGeneration,
        string localNetworkIdShort,
        IEnumerable<GroupMemberTransportSnapshot> members,
        bool serverGloballyAvailable,
        ChatDeliveryPath senderPath = ChatDeliveryPath.Auto,
        string? excludeNetworkIdShort = null)
    {
        var active = members.Where(m =>
            m.Status == GroupMemberTransportStatus.Active
            && !ChatRepository.PeerNetworkIdsEqual(m.NetworkIdShort, localNetworkIdShort)
            && (excludeNetworkIdShort == null
                || !ChatRepository.PeerNetworkIdsEqual(m.NetworkIdShort, excludeNetworkIdShort)));

        return GroupFanOutPlanner.Plan(
            Guid.NewGuid(),
            GroupPayloadKind.TechSenderKeyDistribution,
            localNetworkIdShort,
            active,
            serverGloballyAvailable,
            senderPath,
            payloadCharCount: 0,
            payloadByteCount: EstimatedDistributionPayloadBytes);
    }
#pragma warning restore IDE0060

    /// <summary>
    /// After local apply of Exclude/Ban (data layer) or accepted LeaveNotice — enqueue auto re-share of own key.
    /// </summary>
    public static void NotifyMembershipCut(
        IGroupSenderKeyReshareCoordinator coordinator,
        Guid groupId,
        string removedNetworkIdShort,
        GroupSenderKeyReshareTrigger trigger)
    {
        ArgumentNullException.ThrowIfNull(coordinator);
        coordinator.OnMemberRemoved(groupId, removedNetworkIdShort, trigger);
    }
}
