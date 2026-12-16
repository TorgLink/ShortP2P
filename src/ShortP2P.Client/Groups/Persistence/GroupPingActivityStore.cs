using ShortP2P.Client.Data;
using ShortP2P.Client.Groups.Data;
using ShortP2P.Client.Groups.Models;

namespace ShortP2P.Client.Groups.Persistence;

public interface IGroupPingActivityStore
{
    /// <summary>Record an accepted presence ping from <paramref name="networkId"/> (quorum N criterion).</summary>
    Task RecordAcceptedPingAsync(
        int userId,
        Guid groupId,
        string networkId,
        DateTime acceptedUtc,
        CancellationToken cancellationToken = default);

    /// <summary>NetworkIds with ≥1 accepted ping within the activity window ending at <paramref name="utcNow"/>.</summary>
    Task<IReadOnlySet<string>> GetActiveNetworkIdsAsync(
        int userId,
        Guid groupId,
        DateTime utcNow,
        TimeSpan activityWindow,
        CancellationToken cancellationToken = default);
}

public sealed class GroupPingActivityStore(AppDatabase appDatabase) : IGroupPingActivityStore
{
    public static readonly TimeSpan DefaultActivityWindow = GroupTiming.ActivityAndCrTimeout;

    private readonly AppDatabase _db = appDatabase ?? throw new ArgumentNullException(nameof(appDatabase));

    public async Task RecordAcceptedPingAsync(
        int userId,
        Guid groupId,
        string networkId,
        DateTime acceptedUtc,
        CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        var nid = GroupIds.Canonical(networkId);
        if (nid.Length == 0)
            return;

        await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupPingActivityEntity>()
                .Where(p => p.UserId == userId && p.GroupId == key)
                .ToListAsync()
                .ConfigureAwait(false);
            var existing = rows.FirstOrDefault(p => GroupIds.Equal(p.NetworkId, nid));
            if (existing == null)
            {
                await conn.InsertAsync(new GroupPingActivityEntity
                {
                    UserId = userId,
                    GroupId = key,
                    NetworkId = nid,
                    LastAcceptedPingUtcTicks = acceptedUtc.Ticks
                }).ConfigureAwait(false);
            }
            else if (acceptedUtc.Ticks > existing.LastAcceptedPingUtcTicks)
            {
                existing.LastAcceptedPingUtcTicks = acceptedUtc.Ticks;
                await conn.UpdateAsync(existing).ConfigureAwait(false);
            }
        }).ConfigureAwait(false);
    }

    public async Task<IReadOnlySet<string>> GetActiveNetworkIdsAsync(
        int userId,
        Guid groupId,
        DateTime utcNow,
        TimeSpan activityWindow,
        CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        var cutoff = utcNow - activityWindow;
        return await _db.ReadAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupPingActivityEntity>()
                .Where(p => p.UserId == userId && p.GroupId == key)
                .ToListAsync()
                .ConfigureAwait(false);
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                if (row.LastAcceptedPingUtcTicks >= cutoff.Ticks && row.NetworkId.Length > 0)
                    set.Add(GroupIds.Canonical(row.NetworkId));
            }

            return (IReadOnlySet<string>)set;
        }).ConfigureAwait(false);
    }
}
