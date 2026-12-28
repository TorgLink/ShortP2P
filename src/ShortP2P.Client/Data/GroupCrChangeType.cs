namespace ShortP2P.Client.Data;

/// <summary>Outbound group CR / State kinds for the local outbox.</summary>
public static class GroupCrChangeType
{
    /// <summary>Bootstrap Actual State snapshot after Create Group (§6.1).</summary>
    public const string StatePublish = "StatePublish";

    public const string SetAttachmentPolicy = "SetAttachmentPolicy";
    public const string ApproveMember = "ApproveMember";
    public const string AddMember = "AddMember";
    public const string BanMember = "BanMember";
    public const string UnbanMember = "UnbanMember";

    /// <summary>Delete a group message through the CR path (TRL-107).</summary>
    public const string DeleteMessage = "DeleteMessage";
}
