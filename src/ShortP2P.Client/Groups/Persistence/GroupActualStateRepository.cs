using ShortP2P.Client.Data;
using ShortP2P.Client.Groups.Data;
using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Wire;
using SQLite;

namespace ShortP2P.Client.Groups.Persistence;

public interface IGroupActualStateRepository
{
    Task<GroupActualState?> GetAsync(int userId, Guid groupId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GroupActualState>> ListByUserAsync(int userId, CancellationToken cancellationToken = default);

    Task SaveAsync(GroupActualState state, CancellationToken cancellationToken = default);

    Task DeleteGroupLocalAsync(int userId, Guid groupId, CancellationToken cancellationToken = default);

    Task UpsertStickyBanAsync(
        int userId,
        Guid groupId,
        string networkId,
        BanReasonCode reason,
        string? comment,
        string initiatorNetworkId,
        DateTime bannedUtc,
        CancellationToken cancellationToken = default);

    Task ClearStickyBanAsync(int userId, Guid groupId, string networkId, CancellationToken cancellationToken = default);

    Task<GroupStickyBanEntity?> FindStickyBanAsync(
        int userId,
        Guid groupId,
        string networkId,
        CancellationToken cancellationToken = default);

    Task UpsertJoinRequestAsync(GroupJoinRequestEntity entity, CancellationToken cancellationToken = default);

    Task<GroupJoinRequestEntity?> FindPendingJoinAsync(
        int userId,
        Guid groupId,
        string applicantNetworkId,
        CancellationToken cancellationToken = default);
}

public sealed class GroupActualStateRepository(AppDatabase appDatabase) : IGroupActualStateRepository
{
    private readonly AppDatabase _db = appDatabase ?? throw new ArgumentNullException(nameof(appDatabase));

    public async Task<GroupActualState?> GetAsync(int userId, Guid groupId, CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        return await _db.ReadAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var g = await conn.Table<GroupEntity>()
                .Where(x => x.UserId == userId && x.GroupId == key)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
            if (g == null)
                return null;

            var members = await conn.Table<GroupMembershipEntity>()
                .Where(m => m.UserId == userId && m.GroupId == key)
                .ToListAsync()
                .ConfigureAwait(false);

            return MapState(g, members);
        }).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<GroupActualState>> ListByUserAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        return await _db.ReadAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var groups = await conn.Table<GroupEntity>()
                .Where(g => g.UserId == userId)
                .ToListAsync()
                .ConfigureAwait(false);
            var result = new List<GroupActualState>(groups.Count);
            foreach (var g in groups)
            {
                var members = await conn.Table<GroupMembershipEntity>()
                    .Where(m => m.UserId == userId && m.GroupId == g.GroupId)
                    .ToListAsync()
                    .ConfigureAwait(false);
                result.Add(MapState(g, members));
            }

            return (IReadOnlyList<GroupActualState>)result;
        }).ConfigureAwait(false);
    }

    public async Task SaveAsync(GroupActualState state, CancellationToken cancellationToken = default)
    {
        Require.NotNull(state);
        var key = GroupIds.GuidKey(state.GroupId);
        await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entity = new GroupEntity
            {
                GroupId = key,
                UserId = state.UserId,
                Name = state.Name ?? "",
                Description = state.Description ?? "",
                AvatarId = state.AvatarId,
                Status = (int)state.Status,
                OwnerNetworkId = GroupIds.Canonical(state.OwnerNetworkId),
                AttachmentPolicyJson = GroupJson.SerializeAttachmentPolicy(state.AttachmentPolicy),
                UpdatedUtcTicks = state.UpdatedUtcTicks == 0
                    ? DateTime.UtcNow.Ticks
                    : state.UpdatedUtcTicks
            };

            var existing = await conn.FindAsync<GroupEntity>(key).ConfigureAwait(false);
            if (existing == null || existing.UserId != state.UserId)
                await conn.InsertAsync(entity).ConfigureAwait(false);
            else
                await conn.UpdateAsync(entity).ConfigureAwait(false);

            var oldMembers = await conn.Table<GroupMembershipEntity>()
                .Where(m => m.UserId == state.UserId && m.GroupId == key)
                .ToListAsync()
                .ConfigureAwait(false);
            foreach (var old in oldMembers)
                await conn.DeleteAsync(old).ConfigureAwait(false);

            foreach (var m in state.Members)
            {
                await conn.InsertAsync(new GroupMembershipEntity
                {
                    GroupId = key,
                    UserId = state.UserId,
                    NetworkId = GroupIds.Canonical(m.NetworkId),
                    Fingerprint = m.Fingerprint ?? "",
                    PublicKeyMaterial = m.PublicKeyMaterial,
                    NickName = m.NickName ?? "",
                    AvatarId = m.AvatarId,
                    IsBot = m.IsBot,
                    Role = (int)m.Role,
                    Status = (int)m.Status
                }).ConfigureAwait(false);
            }
        }).ConfigureAwait(false);
    }

    public async Task DeleteGroupLocalAsync(int userId, Guid groupId, CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            await DeleteByGroupAsync<GroupMembershipEntity>(conn, userId, key).ConfigureAwait(false);
            await DeleteByGroupAsync<GroupFeedMessageEntity>(conn, userId, key).ConfigureAwait(false);
            await DeleteByGroupAsync<GroupChangeRequestEntity>(conn, userId, key).ConfigureAwait(false);
            await DeleteByGroupAsync<GroupChangeVoteEntity>(conn, userId, key).ConfigureAwait(false);
            await DeleteByGroupAsync<GroupPingActivityEntity>(conn, userId, key).ConfigureAwait(false);
            await DeleteByGroupAsync<GroupSenderKeyEntity>(conn, userId, key).ConfigureAwait(false);
            await DeleteByGroupAsync<GroupJoinRequestEntity>(conn, userId, key).ConfigureAwait(false);
            // Sticky bans intentionally retained across local wipe of membership/feed.
            var g = await conn.FindAsync<GroupEntity>(key).ConfigureAwait(false);
            if (g != null && g.UserId == userId)
                await conn.DeleteAsync(g).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    public async Task UpsertStickyBanAsync(
        int userId,
        Guid groupId,
        string networkId,
        BanReasonCode reason,
        string? comment,
        string initiatorNetworkId,
        DateTime bannedUtc,
        CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        var nid = GroupIds.Canonical(networkId);
        var clipped = ClipBanComment(comment);
        await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = await FindStickyBanConnAsync(conn, userId, key, nid).ConfigureAwait(false);
            if (existing == null)
            {
                await conn.InsertAsync(new GroupStickyBanEntity
                {
                    UserId = userId,
                    GroupId = key,
                    NetworkId = nid,
                    BanReason = (int)reason,
                    BanReasonComment = clipped,
                    InitiatorNetworkId = GroupIds.Canonical(initiatorNetworkId),
                    BannedUtcTicks = bannedUtc.Ticks
                }).ConfigureAwait(false);
            }
            else
            {
                existing.BanReason = (int)reason;
                existing.BanReasonComment = clipped;
                existing.InitiatorNetworkId = GroupIds.Canonical(initiatorNetworkId);
                existing.BannedUtcTicks = bannedUtc.Ticks;
                await conn.UpdateAsync(existing).ConfigureAwait(false);
            }
        }).ConfigureAwait(false);
    }

    public async Task ClearStickyBanAsync(
        int userId,
        Guid groupId,
        string networkId,
        CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        var nid = GroupIds.Canonical(networkId);
        await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = await FindStickyBanConnAsync(conn, userId, key, nid).ConfigureAwait(false);
            if (existing != null)
                await conn.DeleteAsync(existing).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    public async Task<GroupStickyBanEntity?> FindStickyBanAsync(
        int userId,
        Guid groupId,
        string networkId,
        CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        var nid = GroupIds.Canonical(networkId);
        return await _db.ReadAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await FindStickyBanConnAsync(conn, userId, key, nid).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    public async Task UpsertJoinRequestAsync(
        GroupJoinRequestEntity entity,
        CancellationToken cancellationToken = default)
    {
        Require.NotNull(entity);
        entity.GroupId = GroupIds.GuidKey(GroupIds.ParseGuid(entity.GroupId));
        entity.ApplicantNetworkId = GroupIds.Canonical(entity.ApplicantNetworkId);
        await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = await conn.FindAsync<GroupJoinRequestEntity>(entity.JoinRequestId).ConfigureAwait(false);
            if (existing == null)
                await conn.InsertAsync(entity).ConfigureAwait(false);
            else
                await conn.UpdateAsync(entity).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    public async Task<GroupJoinRequestEntity?> FindPendingJoinAsync(
        int userId,
        Guid groupId,
        string applicantNetworkId,
        CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        var nid = GroupIds.Canonical(applicantNetworkId);
        var pending = (int)GroupJoinRequestStatus.Pending;
        return await _db.ReadAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupJoinRequestEntity>()
                .Where(j => j.UserId == userId && j.GroupId == key && j.Status == pending)
                .ToListAsync()
                .ConfigureAwait(false);
            return rows.FirstOrDefault(j => GroupIds.Equal(j.ApplicantNetworkId, nid));
        }).ConfigureAwait(false);
    }

    private static async Task<GroupStickyBanEntity?> FindStickyBanConnAsync(
        SQLiteAsyncConnection conn,
        int userId,
        string groupId,
        string networkId)
    {
        var rows = await conn.Table<GroupStickyBanEntity>()
            .Where(b => b.UserId == userId && b.GroupId == groupId)
            .ToListAsync()
            .ConfigureAwait(false);
        return rows.FirstOrDefault(b => GroupIds.Equal(b.NetworkId, networkId));
    }

    private static async Task DeleteByGroupAsync<T>(SQLiteAsyncConnection conn, int userId, string groupId)
        where T : class, new()
    {
        // sqlite-net async API has no GetMapping; map known group tables explicitly.
        var table = typeof(T).Name switch
        {
            nameof(GroupMembershipEntity) => "group_memberships",
            nameof(GroupStickyBanEntity) => "group_sticky_bans",
            nameof(GroupJoinRequestEntity) => "group_join_requests",
            nameof(GroupChangeRequestEntity) => "group_change_requests",
            nameof(GroupChangeVoteEntity) => "group_change_votes",
            nameof(GroupPingActivityEntity) => "group_ping_activity",
            nameof(GroupSenderKeyEntity) => "group_sender_keys",
            nameof(GroupFeedMessageEntity) => "group_feed_messages",
            nameof(GroupEntity) => "group_actual_state",
            _ => throw new InvalidOperationException($"Unsupported group table type {typeof(T).Name}.")
        };
        await conn.ExecuteAsync($"DELETE FROM {table} WHERE UserId = ? AND GroupId = ?", userId, groupId)
            .ConfigureAwait(false);
    }

    private static GroupActualState MapState(GroupEntity g, List<GroupMembershipEntity> members) =>
        new()
        {
            GroupId = GroupIds.ParseGuid(g.GroupId),
            UserId = g.UserId,
            Name = g.Name,
            Description = g.Description,
            AvatarId = g.AvatarId,
            Status = (GroupLifecycleStatus)g.Status,
            OwnerNetworkId = g.OwnerNetworkId,
            AttachmentPolicy = GroupJson.DeserializeAttachmentPolicy(g.AttachmentPolicyJson),
            UpdatedUtcTicks = g.UpdatedUtcTicks,
            Members = [.. members.Select(m => new GroupMembership
            {
                GroupId = GroupIds.ParseGuid(m.GroupId),
                NetworkId = m.NetworkId,
                Fingerprint = m.Fingerprint,
                PublicKeyMaterial = m.PublicKeyMaterial,
                NickName = m.NickName,
                AvatarId = m.AvatarId,
                IsBot = m.IsBot,
                Role = (GroupRole)m.Role,
                Status = (GroupMemberStatus)m.Status
            })]
        };

    internal static string? ClipBanComment(string? comment)
    {
        if (string.IsNullOrEmpty(comment))
            return comment;
        return comment.Length <= BanReasonLimits.CommentMaxLength
            ? comment
            : comment[..BanReasonLimits.CommentMaxLength];
    }
}
