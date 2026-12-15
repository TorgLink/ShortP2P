using ShortP2P.Client.Data;
using ShortP2P.Client.Groups.Data;

namespace ShortP2P.Client.Groups.Persistence;

public interface IGroupSenderKeyringRepository
{
    Task UpsertAsync(GroupSenderKeyEntity entity, CancellationToken cancellationToken = default);

    Task<GroupSenderKeyEntity?> GetAsync(
        int userId,
        Guid groupId,
        string senderNetworkId,
        CancellationToken cancellationToken = default);

    Task<GroupSenderKeyEntity?> GetSelfAsync(
        int userId,
        Guid groupId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GroupSenderKeyEntity>> ListForGroupAsync(
        int userId,
        Guid groupId,
        CancellationToken cancellationToken = default);

    Task DeleteSenderAsync(
        int userId,
        Guid groupId,
        string senderNetworkId,
        CancellationToken cancellationToken = default);

    Task ClearGroupAsync(int userId, Guid groupId, CancellationToken cancellationToken = default);
}

public sealed class GroupSenderKeyringRepository(AppDatabase appDatabase) : IGroupSenderKeyringRepository
{
    private readonly AppDatabase _db = appDatabase ?? throw new ArgumentNullException(nameof(appDatabase));

    public async Task UpsertAsync(GroupSenderKeyEntity entity, CancellationToken cancellationToken = default)
    {
        Require.NotNull(entity);
        entity.GroupId = NormalizeGroupId(entity.GroupId);
        entity.SenderNetworkId = GroupIds.Canonical(entity.SenderNetworkId);
        if (entity.UpdatedUtcTicks == 0)
            entity.UpdatedUtcTicks = DateTime.UtcNow.Ticks;

        await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = await FindConnAsync(conn, entity.UserId, entity.GroupId, entity.SenderNetworkId)
                .ConfigureAwait(false);
            if (existing == null)
            {
                await conn.InsertAsync(entity).ConfigureAwait(false);
            }
            else
            {
                entity.Id = existing.Id;
                await conn.UpdateAsync(entity).ConfigureAwait(false);
            }
        }).ConfigureAwait(false);
    }

    public async Task<GroupSenderKeyEntity?> GetAsync(
        int userId,
        Guid groupId,
        string senderNetworkId,
        CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        var nid = GroupIds.Canonical(senderNetworkId);
        return await _db.ReadAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await FindConnAsync(conn, userId, key, nid).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    public async Task<GroupSenderKeyEntity?> GetSelfAsync(
        int userId,
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        return await _db.ReadAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupSenderKeyEntity>()
                .Where(k => k.UserId == userId && k.GroupId == key && k.IsSelf)
                .ToListAsync()
                .ConfigureAwait(false);
            return rows.FirstOrDefault();
        }).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<GroupSenderKeyEntity>> ListForGroupAsync(
        int userId,
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        return await _db.ReadAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return (IReadOnlyList<GroupSenderKeyEntity>)await conn.Table<GroupSenderKeyEntity>()
                .Where(k => k.UserId == userId && k.GroupId == key)
                .ToListAsync()
                .ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    public async Task DeleteSenderAsync(
        int userId,
        Guid groupId,
        string senderNetworkId,
        CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        var nid = GroupIds.Canonical(senderNetworkId);
        await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = await FindConnAsync(conn, userId, key, nid).ConfigureAwait(false);
            if (existing != null)
                await conn.DeleteAsync(existing).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    public async Task ClearGroupAsync(int userId, Guid groupId, CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            await conn.ExecuteAsync(
                    "DELETE FROM group_sender_keys WHERE UserId = ? AND GroupId = ?",
                    userId,
                    key)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private static async Task<GroupSenderKeyEntity?> FindConnAsync(
        SQLite.SQLiteAsyncConnection conn,
        int userId,
        string groupId,
        string senderNetworkId)
    {
        var rows = await conn.Table<GroupSenderKeyEntity>()
            .Where(k => k.UserId == userId && k.GroupId == groupId)
            .ToListAsync()
            .ConfigureAwait(false);
        return rows.FirstOrDefault(k => GroupIds.Equal(k.SenderNetworkId, senderNetworkId));
    }

    private static string NormalizeGroupId(string groupId)
    {
        if (Guid.TryParse(groupId, out var g))
            return GroupIds.GuidKey(g);
        return groupId;
    }
}
