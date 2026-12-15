using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Persistence;
using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Engine;

internal static class GroupRights
{
    public static GroupMembership? Find(GroupActualState state, string networkId)
    {
        var nid = GroupIds.Canonical(networkId);
        return state.Members.FirstOrDefault(m => GroupIds.Equal(m.NetworkId, nid));
    }

    public static bool IsActiveOwner(GroupMembership? m) =>
        m is { Status: GroupMemberStatus.Active, Role: GroupRole.Owner };

    public static bool IsActiveAdmin(GroupMembership? m) =>
        m is { Status: GroupMemberStatus.Active, Role: GroupRole.Admin };

    public static bool CanWriteMsg(GroupMembership? m) =>
        m is { Status: GroupMemberStatus.Active, IsBot: false } or { Status: GroupMemberStatus.Active, IsBot: true }
            ? m.Status == GroupMemberStatus.Active
            : false;

    public static bool CanInitiateCr(GroupMembership? initiator, GroupChangeType type, out string? reject)
    {
        reject = null;
        if (initiator == null)
        {
            reject = "Initiator is not a member.";
            return false;
        }

        if (initiator.IsBot)
        {
            reject = "Bots cannot initiate CR in v1.";
            return false;
        }

        if (initiator.Status != GroupMemberStatus.Active)
        {
            reject = "Initiator is not Active.";
            return false;
        }

        return type switch
        {
            GroupChangeType.ChangeOwner or GroupChangeType.AddAdmin or GroupChangeType.RemoveAdmin
                or GroupChangeType.SetName or GroupChangeType.SetAvatar or GroupChangeType.SetAttachmentPolicy
                => RequireOwner(initiator, out reject),
            GroupChangeType.ApproveMember or GroupChangeType.AddMember or GroupChangeType.ExcludeMember
                or GroupChangeType.BanMember or GroupChangeType.UnbanMember
                => RequireOwnerOrActiveAdmin(initiator, out reject),
            _ => RejectUnknown(type, out reject)
        };
    }

    public static bool AdminMayActOn(GroupMembership actor, GroupMembership? target, out string? reject)
    {
        reject = null;
        if (IsActiveOwner(actor))
            return true;
        if (!IsActiveAdmin(actor))
        {
            reject = "Actor is not Active Admin/Owner.";
            return false;
        }

        if (target == null)
            return true;
        if (target.Role is GroupRole.Owner or GroupRole.Admin)
        {
            reject = "Admin cannot act on Owner or Admin.";
            return false;
        }

        return true;
    }

    private static bool RequireOwner(GroupMembership m, out string? reject)
    {
        if (IsActiveOwner(m))
        {
            reject = null;
            return true;
        }

        reject = "Only Active Owner may perform this CR.";
        return false;
    }

    private static bool RequireOwnerOrActiveAdmin(GroupMembership m, out string? reject)
    {
        if (IsActiveOwner(m) || IsActiveAdmin(m))
        {
            reject = null;
            return true;
        }

        reject = "Only Active Owner or Active Admin may perform this CR.";
        return false;
    }

    private static bool RejectUnknown(GroupChangeType type, out string? reject)
    {
        reject = $"Unknown or unsupported ChangeType: {type}.";
        return false;
    }
}
