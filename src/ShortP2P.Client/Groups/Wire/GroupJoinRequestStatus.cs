namespace ShortP2P.Client.Groups.Wire;

/// <summary>Join request status. No Rejected — explicit RejectMember CR does not exist.</summary>
public enum GroupJoinRequestStatus : byte
{
    Pending = 0,
    Approved = 1,
    Expired = 2,
    Cancelled = 3
}
