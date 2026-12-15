namespace ShortP2P.Client.Groups.Wire;

/// <summary>
/// Change Request types for the CR contour. Leave is not a CR (TECH LeaveNotice).
/// RejectMember does not exist — join either Approves or expires/cancels.
/// </summary>
public enum GroupChangeType : byte
{
    ChangeOwner = 1,
    AddAdmin = 2,
    RemoveAdmin = 3,
    SetName = 4,
    SetAvatar = 5,
    SetAttachmentPolicy = 6,
    ApproveMember = 7,
    AddMember = 8,
    ExcludeMember = 9,
    BanMember = 10,
    UnbanMember = 11
}
