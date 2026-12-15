namespace ShortP2P.Client.Groups.Transport;

/// <summary>
/// TRL-76 / §2 #27: Leave is NOT a CR — signed TECH LeaveNotice (no quorum).
/// Wire body is opaque ciphertext/signature; transport validates shape and invokes verify hooks.
/// TODO(data-layer): Actual State apply (Status=Left, Role kept for history) lives outside this type.
/// </summary>
public sealed record GroupLeaveNoticeEnvelope(
    Guid GroupId,
    string LeavingNetworkIdShort,
    DateTimeOffset CreatedUtc,
    /// <summary>Opaque signed payload (client identity signature over canonical bytes).</summary>
    byte[] SignedPayload,
    GroupRetentionClass RetentionClass = GroupRetentionClass.State);

public enum GroupLeaveNoticeVerifyResult : byte
{
    Accepted = 0,
    /// <summary>Owner Leave without prior ChangeOwner — REJECT (§2 #27 / §4.3).</summary>
    RejectOwnerWithoutChangeOwner = 1,
    BadSignature = 2,
    UnknownGroup = 3,
    AlreadyLeft = 4
}

/// <summary>
/// Data-layer hook: mark membership Left after signature verify.
/// TODO(data-layer): implement against SQLite Actual State engine.
/// </summary>
public interface IGroupLeaveNoticeApplier
{
    GroupLeaveNoticeVerifyResult TryMarkLeft(Guid groupId, string leavingNetworkIdShort);
}

/// <summary>Crypto/trust hook for LeaveNotice signature check.</summary>
public interface IGroupLeaveNoticeVerifier
{
    bool VerifySignature(GroupLeaveNoticeEnvelope notice);
}

/// <summary>
/// Processes inbound LeaveNotice TECH: verify → mark Left → trigger sender-key re-share hooks.
/// </summary>
public static class GroupLeaveNoticeHandler
{
    public static GroupLeaveNoticeVerifyResult ProcessInbound(
        GroupLeaveNoticeEnvelope notice,
        IGroupLeaveNoticeVerifier verifier,
        IGroupLeaveNoticeApplier applier,
        IGroupSenderKeyReshareCoordinator? reshareCoordinator = null)
    {
        ArgumentNullException.ThrowIfNull(notice);
        ArgumentNullException.ThrowIfNull(verifier);
        ArgumentNullException.ThrowIfNull(applier);

        if (!verifier.VerifySignature(notice))
            return GroupLeaveNoticeVerifyResult.BadSignature;

        var result = applier.TryMarkLeft(notice.GroupId, notice.LeavingNetworkIdShort);
        if (result != GroupLeaveNoticeVerifyResult.Accepted)
            return result;

        reshareCoordinator?.OnMemberRemoved(
            notice.GroupId,
            notice.LeavingNetworkIdShort,
            GroupSenderKeyReshareTrigger.LeaveNotice);

        return GroupLeaveNoticeVerifyResult.Accepted;
    }

    /// <summary>Outbound LeaveNotice is TECH plane, RetentionClass=State for catch-up.</summary>
    public static GroupPayloadKind PayloadKind => GroupPayloadKind.TechLeaveNotice;
}
