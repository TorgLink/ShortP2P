namespace ShortP2P.Client.Groups.Wire;

/// <summary>MSG contour operations (signature only; no quorum).</summary>
public enum GroupMsgKind : byte
{
    Add = 1,
    Edit = 2,
    Delete = 3
}
