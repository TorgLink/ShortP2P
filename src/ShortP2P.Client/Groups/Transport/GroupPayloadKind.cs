namespace ShortP2P.Client.Groups.Transport;

/// <summary>
/// Payload shapes for channel policy matrix §13.3 (TRL-74). Not a second Actual State schema.
/// </summary>
public enum GroupPayloadKind : byte
{
    MsgShortText = 1,
    MsgLongOrCompressedText = 2,
    MsgBinaryBody = 3,
    MsgTransfer = 4,
    MsgEditOrDeleteCompact = 5,
    MsgAttachmentStub = 6,
    CrCompact = 10,
    CrSnapshotOrAvatarBody = 11,
    CrQuorumApprove = 12,
    TechCrDeliveryReceipt = 20,
    TechLeaveNotice = 21,
    TechSenderKeyDistribution = 22,
    TechKeyOrMembershipHint = 23,
    TechAlertCompact = 24,
    UserInfo = 30
}
