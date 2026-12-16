using ShortP2P.Client.Groups.Data;
using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Persistence;
using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Engine;

/// <summary>
/// Local CR apply engine: rights checks, 24h expiry, quorum, Actual State mutation.
/// Signature verification is assumed done by the caller (or injected verifier).
/// </summary>
public sealed class GroupChangeApplyEngine(
    IGroupActualStateRepository actualState,
    IGroupChangeRequestStore changeRequests,
    IGroupPingActivityStore pingActivity,
    IGroupSenderKeyringRepository? senderKeys = null)
{
    private readonly IGroupActualStateRepository _actualState =
        actualState ?? throw new ArgumentNullException(nameof(actualState));
    private readonly IGroupChangeRequestStore _changeRequests =
        changeRequests ?? throw new ArgumentNullException(nameof(changeRequests));
    private readonly IGroupPingActivityStore _pingActivity =
        pingActivity ?? throw new ArgumentNullException(nameof(pingActivity));
    private readonly IGroupSenderKeyringRepository? _senderKeys = senderKeys;

    public TimeSpan CrTimeout { get; init; } = GroupChangeRequestStore.DefaultCrTimeout;
    public TimeSpan PingActivityWindow { get; init; } = GroupPingActivityStore.DefaultActivityWindow;

    /// <summary>Create a new group with the caller as sole Owner (N=0, no CR).</summary>
    public async Task<GroupActualState> CreateGroupAsync(
        int userId,
        Guid groupId,
        string ownerNetworkId,
        string ownerFingerprint,
        string name,
        string? ownerPublicKeyMaterial = null,
        CancellationToken cancellationToken = default)
    {
        var owner = GroupIds.Canonical(ownerNetworkId);
        var state = new GroupActualState
        {
            GroupId = groupId,
            UserId = userId,
            Name = name ?? "",
            OwnerNetworkId = owner,
            Status = GroupLifecycleStatus.Active,
            AttachmentPolicy = AttachmentPolicy.CreateDefault(),
            UpdatedUtcTicks = DateTime.UtcNow.Ticks,
            Members =
            [
                new GroupMembership
                {
                    GroupId = groupId,
                    NetworkId = owner,
                    Fingerprint = ownerFingerprint ?? "",
                    PublicKeyMaterial = ownerPublicKeyMaterial,
                    IsBot = false,
                    Role = GroupRole.Owner,
                    Status = GroupMemberStatus.Active
                }
            ]
        };
        await _actualState.SaveAsync(state, cancellationToken).ConfigureAwait(false);
        return state;
    }

    public async Task<GroupApplyResult> IngestChangeRequestAsync(
        int userId,
        GroupChangeRequest request,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        Require.NotNull(request);

        var existing = await _changeRequests.GetAsync(userId, request.ChangeRequestId, cancellationToken)
            .ConfigureAwait(false);
        if (existing is { Status: GroupChangeRequestStatus.Applied })
            return GroupApplyResult.Duplicate();
        if (existing is { Status: GroupChangeRequestStatus.Expired })
            return GroupApplyResult.Expired("CR already expired.");

        if (utcNow - request.CreateUtc > CrTimeout)
        {
            request.Status = GroupChangeRequestStatus.Expired;
            request.Votes.Clear();
            await _changeRequests.UpsertAsync(userId, request, cancellationToken).ConfigureAwait(false);
            return GroupApplyResult.Expired("CR timed out after 24h.");
        }

        var state = await _actualState.GetAsync(userId, request.GroupId, cancellationToken).ConfigureAwait(false);
        if (state == null)
            return GroupApplyResult.Rejected("Unknown group.");

        var initiator = GroupRights.Find(state, request.InitiatorNetworkId);
        if (!GroupRights.CanInitiateCr(initiator, request.ChangeType, out var rightsReject))
            return GroupApplyResult.Rejected(rightsReject ?? "Rights check failed.");

        var precheck = PrecheckChange(state, request, initiator!);
        if (precheck != null)
            return GroupApplyResult.Rejected(precheck);

        // Merge votes from existing open CR if any.
        if (existing != null)
        {
            foreach (var v in existing.Votes)
            {
                if (request.Votes.All(x => !GroupIds.Equal(x.VoterNetworkId, v.VoterNetworkId)))
                    request.Votes.Add(v);
            }
        }

        request.Status = GroupChangeRequestStatus.Open;
        await _changeRequests.UpsertAsync(userId, request, cancellationToken).ConfigureAwait(false);

        return await TryApplyIfQuorumAsync(userId, request, state, utcNow, cancellationToken).ConfigureAwait(false);
    }

    public async Task<GroupApplyResult> AddVoteAsync(
        int userId,
        Guid changeRequestId,
        GroupChangeVote vote,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        Require.NotNull(vote);
        var request = await _changeRequests.GetAsync(userId, changeRequestId, cancellationToken).ConfigureAwait(false);
        if (request == null)
            return GroupApplyResult.Rejected("Unknown CR.");
        if (request.Status == GroupChangeRequestStatus.Applied)
            return GroupApplyResult.Duplicate();
        if (request.Status == GroupChangeRequestStatus.Expired || utcNow - request.CreateUtc > CrTimeout)
        {
            request.Status = GroupChangeRequestStatus.Expired;
            request.Votes.Clear();
            await _changeRequests.UpsertAsync(userId, request, cancellationToken).ConfigureAwait(false);
            return GroupApplyResult.Expired("CR timed out after 24h.");
        }

        var state = await _actualState.GetAsync(userId, request.GroupId, cancellationToken).ConfigureAwait(false);
        if (state == null)
            return GroupApplyResult.Rejected("Unknown group.");

        var voter = GroupRights.Find(state, vote.VoterNetworkId);
        if (voter is not { Status: GroupMemberStatus.Active } || voter.IsBot)
            return GroupApplyResult.Rejected("Voter cannot vote.");

        await _changeRequests.AddVoteAsync(userId, vote, cancellationToken).ConfigureAwait(false);
        request = await _changeRequests.GetAsync(userId, changeRequestId, cancellationToken).ConfigureAwait(false);
        if (request == null)
            return GroupApplyResult.Rejected("Unknown CR.");

        return await TryApplyIfQuorumAsync(userId, request, state, utcNow, cancellationToken).ConfigureAwait(false);
    }

    public async Task<GroupApplyResult> ApplyLeaveNoticeAsync(
        int userId,
        LeaveNotice notice,
        CancellationToken cancellationToken = default)
    {
        Require.NotNull(notice);
        var state = await _actualState.GetAsync(userId, notice.GroupId, cancellationToken).ConfigureAwait(false);
        if (state == null)
            return GroupApplyResult.Rejected("Unknown group.");

        var member = GroupRights.Find(state, notice.NetworkId);
        if (member == null)
            return GroupApplyResult.Rejected("Not a member.");
        if (member.Role == GroupRole.Owner && GroupIds.Equal(state.OwnerNetworkId, notice.NetworkId))
            return GroupApplyResult.Rejected("Owner cannot Leave without ChangeOwner.");

        // Role kept for history (§2 №49); sticky ban kept.
        member.Status = GroupMemberStatus.Left;
        state.UpdatedUtcTicks = DateTime.UtcNow.Ticks;
        await _actualState.SaveAsync(state, cancellationToken).ConfigureAwait(false);

        if (_senderKeys != null)
            await _senderKeys.DeleteSenderAsync(userId, notice.GroupId, notice.NetworkId, cancellationToken)
                .ConfigureAwait(false);

        return GroupApplyResult.Applied(requiresSenderKeyReshare: true);
    }

    private async Task<GroupApplyResult> TryApplyIfQuorumAsync(
        int userId,
        GroupChangeRequest request,
        GroupActualState state,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var pinged = await _pingActivity.GetActiveNetworkIdsAsync(
                userId,
                request.GroupId,
                utcNow,
                PingActivityWindow,
                cancellationToken)
            .ConfigureAwait(false);

        if (!GroupQuorum.HasQuorum(state, request, pinged, out _, out _, out _))
        {
            await _changeRequests.UpsertAsync(userId, request, cancellationToken).ConfigureAwait(false);
            return GroupApplyResult.Pending("Waiting for quorum.");
        }

        // Re-check initiator rights at apply time (parallel RemoveAdmin / Ban).
        var initiator = GroupRights.Find(state, request.InitiatorNetworkId);
        if (!GroupRights.CanInitiateCr(initiator, request.ChangeType, out var rightsReject))
        {
            request.Status = GroupChangeRequestStatus.Rejected;
            await _changeRequests.UpsertAsync(userId, request, cancellationToken).ConfigureAwait(false);
            return GroupApplyResult.Rejected(rightsReject ?? "Initiator no longer authorized.");
        }

        var applyReject = await ApplyToStateAsync(userId, state, request, cancellationToken).ConfigureAwait(false);
        if (applyReject != null)
        {
            request.Status = GroupChangeRequestStatus.Rejected;
            await _changeRequests.UpsertAsync(userId, request, cancellationToken).ConfigureAwait(false);
            return GroupApplyResult.Rejected(applyReject);
        }

        request.Status = GroupChangeRequestStatus.Applied;
        await _changeRequests.UpsertAsync(userId, request, cancellationToken).ConfigureAwait(false);
        state.UpdatedUtcTicks = utcNow.Ticks;
        await _actualState.SaveAsync(state, cancellationToken).ConfigureAwait(false);

        var reshare = request.ChangeType is GroupChangeType.ExcludeMember or GroupChangeType.BanMember;
        return GroupApplyResult.Applied(requiresSenderKeyReshare: reshare);
    }

    private static string? PrecheckChange(GroupActualState state, GroupChangeRequest request, GroupMembership initiator)
    {
        var data = request.ChangeData;
        return request.ChangeType switch
        {
            GroupChangeType.AddAdmin => PrecheckAddAdmin(state, data),
            GroupChangeType.ChangeOwner => PrecheckChangeOwner(state, data),
            GroupChangeType.BanMember =>
                PrecheckTargetAction(state, initiator, data) ?? PrecheckBan(data),
            GroupChangeType.AddMember or GroupChangeType.ApproveMember or GroupChangeType.ExcludeMember
                or GroupChangeType.UnbanMember or GroupChangeType.RemoveAdmin
                => PrecheckTargetAction(state, initiator, data),
            _ => null
        };
    }

    private static string? PrecheckBan(GroupChangeData data)
    {
        var code = data.BanReason;
        if (code is BanReasonCode.Unspecified || (byte)code > BanReasonLimits.MaxInclusive)
            return "BanReason 1–15 is required for a new BanMember.";
        if (data.BanReasonComment is { Length: > BanReasonLimits.CommentMaxLength })
            data.BanReasonComment = data.BanReasonComment[..BanReasonLimits.CommentMaxLength];
        return null;
    }

    private static string? PrecheckAddAdmin(GroupActualState state, GroupChangeData data)
    {
        if (string.IsNullOrWhiteSpace(data.TargetNetworkId))
            return "TargetNetworkId required.";
        var target = GroupRights.Find(state, data.TargetNetworkId);
        if (target == null)
            return "Target is not a member.";
        if (target.IsBot)
            return "Bots cannot be Admin in v1.";
        if (target.Role == GroupRole.Owner)
            return "Cannot AddAdmin on Owner.";
        return null;
    }

    private static string? PrecheckChangeOwner(GroupActualState state, GroupChangeData data)
    {
        if (string.IsNullOrWhiteSpace(data.TargetNetworkId))
            return "TargetNetworkId required.";
        var target = GroupRights.Find(state, data.TargetNetworkId);
        if (target == null)
            return "Target is not a member.";
        if (target.IsBot)
            return "Bots cannot be Owner in v1.";
        if (target.Status != GroupMemberStatus.Active)
            return "New Owner must be Active.";
        return null;
    }

    private static string? PrecheckTargetAction(
        GroupActualState state,
        GroupMembership initiator,
        GroupChangeData data)
    {
        if (string.IsNullOrWhiteSpace(data.TargetNetworkId))
            return "TargetNetworkId required.";
        var target = GroupRights.Find(state, data.TargetNetworkId);
        if (!GroupRights.AdminMayActOn(initiator, target, out var reject))
            return reject;
        return null;
    }

    private async Task<string?> ApplyToStateAsync(
        int userId,
        GroupActualState state,
        GroupChangeRequest request,
        CancellationToken cancellationToken)
    {
        var data = request.ChangeData;
        switch (request.ChangeType)
        {
            case GroupChangeType.SetName:
                state.Name = data.Name ?? state.Name;
                return null;
            case GroupChangeType.SetAvatar:
                state.AvatarId = data.AvatarId;
                return null;
            case GroupChangeType.SetAttachmentPolicy:
                if (data.AttachmentPolicy == null)
                    return "AttachmentPolicy required.";
                state.AttachmentPolicy = data.AttachmentPolicy.Clone();
                return null;
            case GroupChangeType.AddAdmin:
            {
                var t = GroupRights.Find(state, data.TargetNetworkId!);
                if (t == null) return "Target missing.";
                if (t.IsBot) return "Bots cannot be Admin.";
                t.Role = GroupRole.Admin;
                return null;
            }
            case GroupChangeType.RemoveAdmin:
            {
                var t = GroupRights.Find(state, data.TargetNetworkId!);
                if (t == null) return "Target missing.";
                if (t.Role != GroupRole.Admin) return "Target is not Admin.";
                t.Role = GroupRole.Member;
                return null;
            }
            case GroupChangeType.ChangeOwner:
            {
                var newOwner = GroupRights.Find(state, data.TargetNetworkId!);
                if (newOwner == null) return "Target missing.";
                if (newOwner.IsBot) return "Bots cannot be Owner.";
                var oldOwner = GroupRights.Find(state, state.OwnerNetworkId);
                oldOwner?.Role = GroupRole.Member;
                foreach (var m in state.Members.Where(m => m.Role == GroupRole.Owner))
                {
                    if (!GroupIds.Equal(m.NetworkId, newOwner.NetworkId))
                        m.Role = GroupRole.Member;
                }

                newOwner.Role = GroupRole.Owner;
                newOwner.Status = GroupMemberStatus.Active;
                state.OwnerNetworkId = GroupIds.Canonical(newOwner.NetworkId);
                return null;
            }
            case GroupChangeType.AddMember:
            case GroupChangeType.ApproveMember:
                return await ApplyApproveOrAddAsync(userId, state, request, data, cancellationToken)
                    .ConfigureAwait(false);
            case GroupChangeType.ExcludeMember:
            {
                var t = GroupRights.Find(state, data.TargetNetworkId!);
                if (t == null) return "Target missing.";
                if (t.Role == GroupRole.Owner) return "Cannot exclude Owner.";
                t.Status = GroupMemberStatus.Left;
                if (_senderKeys != null)
                    await _senderKeys.DeleteSenderAsync(userId, state.GroupId, t.NetworkId, cancellationToken)
                        .ConfigureAwait(false);
                return null;
            }
            case GroupChangeType.BanMember:
            {
                var t = GroupRights.Find(state, data.TargetNetworkId!);
                if (t == null) return "Target missing.";
                if (t.Role == GroupRole.Owner) return "Cannot ban Owner.";
                t.Status = GroupMemberStatus.Banned;
                // Role may remain Admin; rights gated by Status (§2 №23).
                await _actualState.UpsertStickyBanAsync(
                        userId,
                        state.GroupId,
                        t.NetworkId,
                        data.BanReason,
                        data.BanReasonComment,
                        request.InitiatorNetworkId,
                        request.CreateUtc,
                        cancellationToken)
                    .ConfigureAwait(false);
                if (_senderKeys != null)
                    await _senderKeys.DeleteSenderAsync(userId, state.GroupId, t.NetworkId, cancellationToken)
                        .ConfigureAwait(false);
                return null;
            }
            case GroupChangeType.UnbanMember:
            {
                var t = GroupRights.Find(state, data.TargetNetworkId!);
                if (t == null) return "Target missing.";
                t.Status = GroupMemberStatus.Active;
                await _actualState.ClearStickyBanAsync(userId, state.GroupId, t.NetworkId, cancellationToken)
                    .ConfigureAwait(false);
                return null;
            }
            default:
                return $"Unsupported ChangeType {request.ChangeType}.";
        }
    }

    private async Task<string?> ApplyApproveOrAddAsync(
        int userId,
        GroupActualState state,
        GroupChangeRequest request,
        GroupChangeData data,
        CancellationToken cancellationToken)
    {
        var nid = GroupIds.Canonical(data.TargetNetworkId);
        if (nid.Length == 0)
            return "TargetNetworkId required.";
        if (data.TargetIsBot && request.ChangeType == GroupChangeType.AddMember)
        {
            // Bots may join as Member only.
        }

        var sticky = await _actualState.FindStickyBanAsync(userId, state.GroupId, nid, cancellationToken)
            .ConfigureAwait(false);

        var existing = GroupRights.Find(state, nid);
        if (existing == null)
        {
            existing = new GroupMembership
            {
                GroupId = state.GroupId,
                NetworkId = nid,
                Fingerprint = data.TargetFingerprint ?? "",
                PublicKeyMaterial = data.TargetPublicKeyMaterial,
                NickName = data.TargetNickName ?? "",
                IsBot = data.TargetIsBot,
                Role = GroupRole.Member,
                Status = sticky != null ? GroupMemberStatus.Banned : GroupMemberStatus.Active
            };
            if (existing.IsBot && existing.Role is GroupRole.Owner or GroupRole.Admin)
                return "Bots cannot be Owner/Admin.";
            state.Members.Add(existing);
        }
        else
        {
            // Rejoin after Leave/Exclude → Role = Member automatically (§2 №49).
            existing.Role = GroupRole.Member;
            existing.Fingerprint = string.IsNullOrEmpty(data.TargetFingerprint)
                ? existing.Fingerprint
                : data.TargetFingerprint;
            if (data.TargetPublicKeyMaterial != null)
                existing.PublicKeyMaterial = data.TargetPublicKeyMaterial;
            if (data.TargetNickName != null)
                existing.NickName = data.TargetNickName;
            existing.IsBot = data.TargetIsBot;
            existing.Status = sticky != null ? GroupMemberStatus.Banned : GroupMemberStatus.Active;
        }

        if (data.JoinRequestId is { } jid)
        {
            await _actualState.UpsertJoinRequestAsync(new GroupJoinRequestEntity
            {
                JoinRequestId = GroupIds.GuidKey(jid),
                UserId = userId,
                GroupId = GroupIds.GuidKey(state.GroupId),
                ApplicantNetworkId = nid,
                Fingerprint = existing.Fingerprint,
                PublicKeyMaterial = existing.PublicKeyMaterial,
                Status = (int)GroupJoinRequestStatus.Approved,
                CreatedUtcTicks = request.CreateUtc.Ticks
            }, cancellationToken).ConfigureAwait(false);
        }

        return null;
    }
}
