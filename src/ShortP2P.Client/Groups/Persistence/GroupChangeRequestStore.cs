using ShortP2P.Client.Data;
using ShortP2P.Client.Groups.Data;
using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Persistence;

public interface IGroupChangeRequestStore
{
    Task UpsertAsync(int userId, GroupChangeRequest request, CancellationToken cancellationToken = default);

    Task<GroupChangeRequest?> GetAsync(
        int userId,
        Guid changeRequestId,
        CancellationToken cancellationToken = default);

    Task AddVoteAsync(int userId, GroupChangeVote vote, CancellationToken cancellationToken = default);

    Task ExpireOpenOlderThanAsync(
        int userId,
        Guid groupId,
        DateTime utcNow,
        TimeSpan timeout,
        CancellationToken cancellationToken = default);
}

public sealed class GroupChangeRequestStore(AppDatabase appDatabase) : IGroupChangeRequestStore
{
    public static readonly TimeSpan DefaultCrTimeout = GroupTiming.ActivityAndCrTimeout;

    private readonly AppDatabase _db = appDatabase ?? throw new ArgumentNullException(nameof(appDatabase));

    public async Task UpsertAsync(int userId, GroupChangeRequest request, CancellationToken cancellationToken = default)
    {
        Require.NotNull(request);
        var entity = new GroupChangeRequestEntity
        {
            ChangeRequestId = GroupIds.GuidKey(request.ChangeRequestId),
            UserId = userId,
            GroupId = GroupIds.GuidKey(request.GroupId),
            ChangeType = (int)request.ChangeType,
            InitiatorNetworkId = GroupIds.Canonical(request.InitiatorNetworkId),
            InitiatorFingerprint = request.InitiatorFingerprint ?? "",
            ChangeDataJson = GroupJson.SerializeChangeData(request.ChangeData),
            CreateUtcTicks = request.CreateUtc.Ticks,
            Status = (int)request.Status
        };

        await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = await conn.FindAsync<GroupChangeRequestEntity>(entity.ChangeRequestId).ConfigureAwait(false);
            if (existing == null)
                await conn.InsertAsync(entity).ConfigureAwait(false);
            else
                await conn.UpdateAsync(entity).ConfigureAwait(false);

            // Replace votes with the in-memory set when provided.
            await conn.ExecuteAsync(
                    "DELETE FROM group_change_votes WHERE UserId = ? AND ChangeRequestId = ?",
                    userId,
                    entity.ChangeRequestId)
                .ConfigureAwait(false);
            foreach (var vote in request.Votes)
            {
                await conn.InsertAsync(new GroupChangeVoteEntity
                {
                    ChangeRequestId = entity.ChangeRequestId,
                    UserId = userId,
                    VoterNetworkId = GroupIds.Canonical(vote.VoterNetworkId),
                    VoterFingerprint = vote.VoterFingerprint ?? "",
                    VotedUtcTicks = vote.VotedUtc.Ticks,
                    Signature = vote.Signature
                }).ConfigureAwait(false);
            }
        }).ConfigureAwait(false);
    }

    public async Task<GroupChangeRequest?> GetAsync(
        int userId,
        Guid changeRequestId,
        CancellationToken cancellationToken = default)
    {
        var id = GroupIds.GuidKey(changeRequestId);
        return await _db.ReadAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = await conn.FindAsync<GroupChangeRequestEntity>(id).ConfigureAwait(false);
            if (row == null || row.UserId != userId)
                return null;
            var votes = await conn.Table<GroupChangeVoteEntity>()
                .Where(v => v.UserId == userId && v.ChangeRequestId == id)
                .ToListAsync()
                .ConfigureAwait(false);
            return Map(row, votes);
        }).ConfigureAwait(false);
    }

    public async Task AddVoteAsync(int userId, GroupChangeVote vote, CancellationToken cancellationToken = default)
    {
        Require.NotNull(vote);
        var crId = GroupIds.GuidKey(vote.ChangeRequestId);
        var voter = GroupIds.Canonical(vote.VoterNetworkId);
        await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = await conn.Table<GroupChangeVoteEntity>()
                .Where(v => v.UserId == userId && v.ChangeRequestId == crId)
                .ToListAsync()
                .ConfigureAwait(false);
            if (existing.Any(v => GroupIds.Equal(v.VoterNetworkId, voter)))
                return; // one vote per NetworkId

            await conn.InsertAsync(new GroupChangeVoteEntity
            {
                ChangeRequestId = crId,
                UserId = userId,
                VoterNetworkId = voter,
                VoterFingerprint = vote.VoterFingerprint ?? "",
                VotedUtcTicks = vote.VotedUtc.Ticks,
                Signature = vote.Signature
            }).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    public async Task ExpireOpenOlderThanAsync(
        int userId,
        Guid groupId,
        DateTime utcNow,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        var key = GroupIds.GuidKey(groupId);
        var cutoff = utcNow - timeout;
        var open = (int)GroupChangeRequestStatus.Open;
        var expired = (int)GroupChangeRequestStatus.Expired;
        await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupChangeRequestEntity>()
                .Where(c => c.UserId == userId && c.GroupId == key && c.Status == open)
                .ToListAsync()
                .ConfigureAwait(false);
            foreach (var row in rows)
            {
                if (row.CreateUtcTicks >= cutoff.Ticks)
                    continue;
                row.Status = expired;
                await conn.UpdateAsync(row).ConfigureAwait(false);
                await conn.ExecuteAsync(
                        "DELETE FROM group_change_votes WHERE UserId = ? AND ChangeRequestId = ?",
                        userId,
                        row.ChangeRequestId)
                    .ConfigureAwait(false);
            }
        }).ConfigureAwait(false);
    }

    private static GroupChangeRequest Map(GroupChangeRequestEntity row, List<GroupChangeVoteEntity> votes) =>
        new()
        {
            ChangeRequestId = GroupIds.ParseGuid(row.ChangeRequestId),
            GroupId = GroupIds.ParseGuid(row.GroupId),
            ChangeType = (GroupChangeType)row.ChangeType,
            InitiatorNetworkId = row.InitiatorNetworkId,
            InitiatorFingerprint = row.InitiatorFingerprint,
            ChangeData = GroupJson.DeserializeChangeData(row.ChangeDataJson),
            CreateUtc = new DateTime(row.CreateUtcTicks, DateTimeKind.Utc),
            Status = (GroupChangeRequestStatus)row.Status,
            Votes = votes.Select(v => new GroupChangeVote
            {
                ChangeRequestId = GroupIds.ParseGuid(v.ChangeRequestId),
                VoterNetworkId = v.VoterNetworkId,
                VoterFingerprint = v.VoterFingerprint,
                VotedUtc = new DateTime(v.VotedUtcTicks, DateTimeKind.Utc),
                Signature = v.Signature
            }).ToList()
        };
}
