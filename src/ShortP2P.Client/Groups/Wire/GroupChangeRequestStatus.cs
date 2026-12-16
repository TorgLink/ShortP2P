namespace ShortP2P.Client.Groups.Wire;

public enum GroupChangeRequestStatus : byte
{
    Open = 0,
    Applied = 1,
    Expired = 2,
    Rejected = 3,
    Cancelled = 4
}
