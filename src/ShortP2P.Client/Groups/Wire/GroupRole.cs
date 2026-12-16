namespace ShortP2P.Client.Groups.Wire;

/// <summary>Membership role in local Actual State (wire uint8).</summary>
public enum GroupRole : byte
{
    Member = 0,
    Admin = 1,
    Owner = 2
}
