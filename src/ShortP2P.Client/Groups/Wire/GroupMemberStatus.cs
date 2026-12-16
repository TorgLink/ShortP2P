namespace ShortP2P.Client.Groups.Wire;

/// <summary>Membership status in local Actual State (wire uint8).</summary>
public enum GroupMemberStatus : byte
{
    Active = 0,
    Banned = 1,
    PendingJoin = 2,
    Left = 3
}
