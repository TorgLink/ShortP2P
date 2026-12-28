using ShortP2P.Client.Data;
using SQLite;

namespace ShortP2P.Client.Services;

/// <summary>
/// Local SQLite persistence for group Actual State and CR outbox.
/// All methods are async; callers must not block the UI thread with GetResult.
/// </summary>
public sealed class GroupRepository(AppDatabase appDatabase)
{
    private readonly AppDatabase _db = appDatabase ?? throw new ArgumentNullException(nameof(appDatabase));

    public static string FormatGroupId(Guid groupId) => groupId.ToString("N");

    public static bool TryParseGroupId(string? raw, out Guid groupId) =>
        Guid.TryParseExact(raw ?? "", "N", out groupId) || Guid.TryParse(raw, out groupId);

    public static string MessengerServerTargetKey(string baseUrl, string fingerprintSha256) =>
        (baseUrl ?? "").Trim().TrimEnd('/') + "|" + (fingerprintSha256 ?? "").Trim();

    public Task<IReadOnlyList<GroupEntity>> ListGroupsForUserAsync(int userId, CancellationToken ct = default) =>
        _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupEntity>()
                .Where(g => g.UserId == userId)
                .ToListAsync()
                .ConfigureAwait(false);
            return (IReadOnlyList<GroupEntity>)rows
                .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        });

    public Task<GroupEntity?> GetGroupAsync(int userId, string groupId, CancellationToken ct = default) =>
        _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            return await conn.Table<GroupEntity>()
                .Where(g => g.UserId == userId && g.GroupId == groupId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
        });

    public Task<IReadOnlyList<GroupMemberEntity>> ListMembersAsync(int userId, string groupId,
        CancellationToken ct = default) =>
        _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupMemberEntity>()
                .Where(m => m.UserId == userId && m.GroupId == groupId)
                .ToListAsync()
                .ConfigureAwait(false);
            return (IReadOnlyList<GroupMemberEntity>)rows;
        });

    public Task<GroupMemberEntity?> GetMemberAsync(int userId, string groupId, string networkId,
        CancellationToken ct = default) =>
        _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            return await conn.Table<GroupMemberEntity>()
                .Where(m => m.UserId == userId && m.GroupId == groupId && m.NetworkId == networkId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
        });

    /// <summary>
    /// Inserts group + members in one write. Does not enqueue outbox (caller does).
    /// </summary>
    public Task UpsertGroupWithMembersAsync(
        GroupEntity group,
        IReadOnlyList<GroupMemberEntity> members,
        CancellationToken ct = default)
    {
        if (group == null)
            throw new ArgumentNullException(nameof(group));
        if (members == null)
            throw new ArgumentNullException(nameof(members));
        return _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var existing = await conn.Table<GroupEntity>()
                .Where(g => g.UserId == group.UserId && g.GroupId == group.GroupId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
            if (existing == null)
                await conn.InsertAsync(group).ConfigureAwait(false);
            else
                await conn.UpdateAsync(group).ConfigureAwait(false);

            var oldMembers = await conn.Table<GroupMemberEntity>()
                .Where(m => m.UserId == group.UserId && m.GroupId == group.GroupId)
                .ToListAsync()
                .ConfigureAwait(false);
            foreach (var old in oldMembers)
                await conn.DeleteAsync(old).ConfigureAwait(false);

            foreach (var m in members)
            {
                m.UserId = group.UserId;
                m.GroupId = group.GroupId;
                await conn.InsertAsync(m).ConfigureAwait(false);
            }
        });
    }

    public Task UpdateGroupAsync(GroupEntity group, CancellationToken ct = default)
    {
        if (group == null)
            throw new ArgumentNullException(nameof(group));
        return _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            await conn.UpdateAsync(group).ConfigureAwait(false);
        });
    }

    public Task UpsertMemberAsync(GroupMemberEntity member, CancellationToken ct = default)
    {
        if (member == null)
            throw new ArgumentNullException(nameof(member));
        return _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var existing = await conn.Table<GroupMemberEntity>()
                .Where(m =>
                    m.UserId == member.UserId &&
                    m.GroupId == member.GroupId &&
                    m.NetworkId == member.NetworkId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
            if (existing == null)
            {
                await conn.InsertAsync(member).ConfigureAwait(false);
                return;
            }

            member.Id = existing.Id;
            await conn.UpdateAsync(member).ConfigureAwait(false);
        });
    }

    public Task DeleteMemberAsync(int userId, string groupId, string networkId, CancellationToken ct = default) =>
        _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var existing = await conn.Table<GroupMemberEntity>()
                .Where(m => m.UserId == userId && m.GroupId == groupId && m.NetworkId == networkId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
            if (existing != null)
                await conn.DeleteAsync(existing).ConfigureAwait(false);
        });

    /// <summary>
    /// Enqueues a CR if <paramref name="crId"/> is new for this user. Returns false if already present.
    /// </summary>
    public Task<bool> TryEnqueueOutboxAsync(
        GroupCrOutboxEntity outbox,
        IReadOnlyList<GroupCrOutboxTargetEntity> targets,
        CancellationToken ct = default)
    {
        if (outbox == null)
            throw new ArgumentNullException(nameof(outbox));
        if (targets == null)
            throw new ArgumentNullException(nameof(targets));
        return _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var dup = await conn.Table<GroupCrOutboxEntity>()
                .Where(o => o.UserId == outbox.UserId && o.CrId == outbox.CrId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
            if (dup != null)
                return false;

            await conn.InsertAsync(outbox).ConfigureAwait(false);
            foreach (var t in targets)
            {
                t.OutboxId = outbox.OutboxId;
                await conn.InsertAsync(t).ConfigureAwait(false);
            }

            return true;
        });
    }

    /// <summary>
    /// Enqueues a CR and applies the related local message projection change in one transaction.
    /// Used by DeleteMessage: a hard-delete marker or pending-delete flag must not diverge from its outbox row.
    /// Returns false when <paramref name="outbox"/> already exists for this user.
    /// </summary>
    public Task<bool> TryEnqueueOutboxAndUpsertLocalMessageAsync(
        GroupCrOutboxEntity outbox,
        IReadOnlyList<GroupCrOutboxTargetEntity> targets,
        GroupLocalMessageEntity message,
        CancellationToken ct = default)
    {
        if (outbox == null)
            throw new ArgumentNullException(nameof(outbox));
        if (targets == null)
            throw new ArgumentNullException(nameof(targets));
        if (message == null)
            throw new ArgumentNullException(nameof(message));
        return _db.WriteAsync(async conn =>
        {
            var enqueued = false;
            await conn.RunInTransactionAsync(tx =>
            {
                ct.ThrowIfCancellationRequested();
                var dup = tx.Table<GroupCrOutboxEntity>()
                    .Where(o => o.UserId == outbox.UserId && o.CrId == outbox.CrId)
                    .FirstOrDefault();
                if (dup != null)
                    return;

                tx.Insert(outbox);
                foreach (var t in targets)
                {
                    t.OutboxId = outbox.OutboxId;
                    tx.Insert(t);
                }

                var existing = tx.Table<GroupLocalMessageEntity>()
                    .Where(m => m.UserId == message.UserId && m.MessageId == message.MessageId)
                    .FirstOrDefault();
                if (existing == null)
                    tx.Insert(message);
                else
                    tx.Update(message);

                enqueued = true;
            }).ConfigureAwait(false);
            return enqueued;
        });
    }

    /// <summary>
    /// Enqueues a DeleteMessage CR, physically removes the message row with its content,
    /// and stores only the minimal hard-delete marker in the same transaction.
    /// Returns false when <paramref name="outbox"/> already exists for this user.
    /// </summary>
    public Task<bool> TryEnqueueOutboxAndDeleteLocalMessageAsync(
        GroupCrOutboxEntity outbox,
        IReadOnlyList<GroupCrOutboxTargetEntity> targets,
        GroupMessageDeletionEntity deletion,
        CancellationToken ct = default)
    {
        if (outbox == null)
            throw new ArgumentNullException(nameof(outbox));
        if (targets == null)
            throw new ArgumentNullException(nameof(targets));
        if (deletion == null)
            throw new ArgumentNullException(nameof(deletion));
        return _db.WriteAsync(async conn =>
        {
            var enqueued = false;
            await conn.RunInTransactionAsync(tx =>
            {
                ct.ThrowIfCancellationRequested();
                var dup = tx.Table<GroupCrOutboxEntity>()
                    .Where(o => o.UserId == outbox.UserId && o.CrId == outbox.CrId)
                    .FirstOrDefault();
                if (dup != null)
                    return;

                tx.Insert(outbox);
                foreach (var t in targets)
                {
                    t.OutboxId = outbox.OutboxId;
                    tx.Insert(t);
                }

                var existing = tx.Table<GroupLocalMessageEntity>()
                    .Where(m =>
                        m.UserId == outbox.UserId &&
                        m.GroupId == outbox.GroupId &&
                        m.MessageId == deletion.MessageId)
                    .FirstOrDefault();
                if (existing != null)
                    tx.Delete(existing);

                tx.InsertOrReplace(deletion);
                enqueued = true;
            }).ConfigureAwait(false);
            return enqueued;
        });
    }

    /// <summary>True when a hard-delete marker exists for this message.</summary>
    public Task<bool> IsMessageDeletedAsync(
        int userId,
        string groupId,
        string messageId,
        CancellationToken ct = default) =>
        _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var marker = await conn.Table<GroupMessageDeletionEntity>()
                .Where(m => m.UserId == userId && m.GroupId == groupId && m.MessageId == messageId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
            return marker != null;
        });

    public Task<IReadOnlyList<GroupCrOutboxEntity>> ListOutboxesByChangeTypeAsync(
        int userId,
        string changeType,
        CancellationToken ct = default) =>
        _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupCrOutboxEntity>()
                .Where(o => o.UserId == userId && o.ChangeType == changeType)
                .ToListAsync()
                .ConfigureAwait(false);
            return (IReadOnlyList<GroupCrOutboxEntity>)rows;
        });

    public Task UpsertPendingDeleteCrAsync(
        GroupPendingDeleteCrEntity pending,
        CancellationToken ct = default)
    {
        if (pending == null)
            throw new ArgumentNullException(nameof(pending));
        return _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            await conn.InsertOrReplaceAsync(pending).ConfigureAwait(false);
        });
    }

    public Task<IReadOnlyList<GroupPendingDeleteCrEntity>> ListPendingDeleteCrsAsync(
        int userId,
        CancellationToken ct = default) =>
        _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupPendingDeleteCrEntity>()
                .Where(p => p.UserId == userId)
                .ToListAsync()
                .ConfigureAwait(false);
            return (IReadOnlyList<GroupPendingDeleteCrEntity>)rows;
        });

    public Task DeletePendingDeleteCrAsync(
        int userId,
        string crId,
        CancellationToken ct = default) =>
        _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var row = await conn.Table<GroupPendingDeleteCrEntity>()
                .Where(p => p.UserId == userId && p.CrId == crId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
            if (row != null)
                await conn.DeleteAsync(row).ConfigureAwait(false);
        });

    public Task UpsertPendingVoteAsync(
        GroupPendingVoteEntity vote,
        CancellationToken ct = default)
    {
        if (vote == null)
            throw new ArgumentNullException(nameof(vote));
        return _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            await conn.InsertOrReplaceAsync(vote).ConfigureAwait(false);
        });
    }

    public Task<IReadOnlyList<GroupPendingVoteEntity>> ListPendingVotesAsync(
        int userId,
        CancellationToken ct = default) =>
        _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupPendingVoteEntity>()
                .Where(v => v.UserId == userId)
                .ToListAsync()
                .ConfigureAwait(false);
            return (IReadOnlyList<GroupPendingVoteEntity>)rows;
        });

    public Task<GroupPendingVoteEntity?> GetPendingVoteAsync(
        int userId,
        string crId,
        CancellationToken ct = default) =>
        _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            return await conn.Table<GroupPendingVoteEntity>()
                .Where(v => v.UserId == userId && v.CrId == crId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
        });

    public Task DeletePendingVoteAsync(
        int userId,
        string crId,
        CancellationToken ct = default) =>
        _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var row = await conn.Table<GroupPendingVoteEntity>()
                .Where(v => v.UserId == userId && v.CrId == crId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
            if (row != null)
                await conn.DeleteAsync(row).ConfigureAwait(false);
        });

    public Task UpsertPendingActionAsync(
        GroupPendingActionEntity pending,
        CancellationToken ct = default)
    {
        if (pending == null)
            throw new ArgumentNullException(nameof(pending));
        return _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            await conn.InsertOrReplaceAsync(pending).ConfigureAwait(false);
        });
    }

    public Task<IReadOnlyList<GroupPendingActionEntity>> ListPendingActionsAsync(
        int userId,
        CancellationToken ct = default) =>
        _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupPendingActionEntity>()
                .Where(p => p.UserId == userId)
                .ToListAsync()
                .ConfigureAwait(false);
            return (IReadOnlyList<GroupPendingActionEntity>)rows;
        });

    public Task DeletePendingActionAsync(
        int userId,
        string crId,
        CancellationToken ct = default) =>
        _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var row = await conn.Table<GroupPendingActionEntity>()
                .Where(p => p.UserId == userId && p.CrId == crId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
            if (row != null)
                await conn.DeleteAsync(row).ConfigureAwait(false);
        });

    /// <summary>
    /// Applies an accepted remote DeleteMessage CR: remove the live message row and
    /// store only the minimal marker, then drop the pending CR if one was tracked.
    /// </summary>
    public Task ApplyIncomingHardDeleteAsync(
        GroupMessageDeletionEntity deletion,
        string? acceptedCrId,
        CancellationToken ct = default)
    {
        if (deletion == null)
            throw new ArgumentNullException(nameof(deletion));
        return _db.WriteAsync(async conn =>
        {
            await conn.RunInTransactionAsync(tx =>
            {
                ct.ThrowIfCancellationRequested();
                var existing = tx.Table<GroupLocalMessageEntity>()
                    .Where(m =>
                        m.UserId == deletion.UserId &&
                        m.GroupId == deletion.GroupId &&
                        m.MessageId == deletion.MessageId)
                    .FirstOrDefault();
                if (existing != null)
                    tx.Delete(existing);
                tx.InsertOrReplace(deletion);

                if (!string.IsNullOrWhiteSpace(acceptedCrId))
                {
                    var pending = tx.Table<GroupPendingDeleteCrEntity>()
                        .Where(p => p.UserId == deletion.UserId && p.CrId == acceptedCrId)
                        .FirstOrDefault();
                    if (pending != null)
                        tx.Delete(pending);
                }
            }).ConfigureAwait(false);
        });
    }

    public Task<IReadOnlyList<(GroupCrOutboxEntity Outbox, GroupCrOutboxTargetEntity Target)>>
        ListDueOutboxTargetsAsync(int maxRows, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow.Ticks;
        var messengerServer = GroupCrOutboxTargetKind.MessengerServer;
        return _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var pending = (int)GroupCrOutboxTargetStatus.Pending;
            var failed = (int)GroupCrOutboxTargetStatus.Failed;
            var pendingRows = await conn.Table<GroupCrOutboxTargetEntity>()
                .Where(t => t.Status == pending)
                .ToListAsync()
                .ConfigureAwait(false);
            var failedRows = await conn.Table<GroupCrOutboxTargetEntity>()
                .Where(t => t.Status == failed)
                .ToListAsync()
                .ConfigureAwait(false);

            var due = new List<(GroupCrOutboxEntity, GroupCrOutboxTargetEntity)>();
            foreach (var t in pendingRows.Concat(failedRows))
            {
                if (due.Count >= maxRows)
                    break;
                // Only MessengerServer is delivered today; peer-kind placeholders must not
                // consume the per-tick budget or starve real sends.
                if (!string.Equals(t.TargetKind, messengerServer, StringComparison.Ordinal))
                    continue;
                var outbox = await conn.Table<GroupCrOutboxEntity>()
                    .Where(o => o.OutboxId == t.OutboxId)
                    .FirstOrDefaultAsync()
                    .ConfigureAwait(false);
                if (outbox == null)
                    continue;
                if (outbox.NextAttemptUtcTicks > now)
                    continue;
                due.Add((outbox, t));
            }

            return (IReadOnlyList<(GroupCrOutboxEntity, GroupCrOutboxTargetEntity)>)due;
        });
    }

    public Task MarkOutboxTargetAsync(
        int targetRowId,
        GroupCrOutboxTargetStatus status,
        string? lastError,
        long nextAttemptUtcTicks,
        CancellationToken ct = default) =>
        _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var row = await conn.Table<GroupCrOutboxTargetEntity>()
                .Where(t => t.Id == targetRowId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
            if (row == null)
                return;

            row.Status = (int)status;
            row.Attempts += 1;
            row.LastError = lastError;
            row.LastAttemptUtcTicks = DateTime.UtcNow.Ticks;
            await conn.UpdateAsync(row).ConfigureAwait(false);

            var outbox = await conn.Table<GroupCrOutboxEntity>()
                .Where(o => o.OutboxId == row.OutboxId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
            if (outbox != null)
            {
                outbox.NextAttemptUtcTicks = nextAttemptUtcTicks;
                await conn.UpdateAsync(outbox).ConfigureAwait(false);
            }
        });

    public Task UpsertLocalMessageAsync(GroupLocalMessageEntity message, CancellationToken ct = default)
    {
        if (message == null)
            throw new ArgumentNullException(nameof(message));
        return _db.WriteAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var existing = await conn.Table<GroupLocalMessageEntity>()
                .Where(m => m.UserId == message.UserId && m.MessageId == message.MessageId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
            if (existing == null)
                await conn.InsertAsync(message).ConfigureAwait(false);
            else
                await conn.UpdateAsync(message).ConfigureAwait(false);
        });
    }

    public Task<IReadOnlyList<GroupLocalMessageEntity>> ListLocalMessagesAsync(
        int userId,
        string groupId,
        CancellationToken ct = default) =>
        _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupLocalMessageEntity>()
                .Where(m => m.UserId == userId && m.GroupId == groupId)
                .ToListAsync()
                .ConfigureAwait(false);
            return (IReadOnlyList<GroupLocalMessageEntity>)rows
                .OrderBy(m => m.CreatedUtcTicks)
                .ThenBy(m => m.MessageId, StringComparer.Ordinal)
                .ToList();
        });

    public Task<GroupLocalMessageEntity?> GetLocalMessageAsync(
        int userId,
        string messageId,
        CancellationToken ct = default) =>
        _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            return await conn.Table<GroupLocalMessageEntity>()
                .Where(m => m.UserId == userId && m.MessageId == messageId)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);
        });

    public Task<IReadOnlyList<GroupLocalMessageEntity>> ListDueOutgoingLocalMessagesAsync(
        int userId,
        int maxRows,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow.Ticks;
        var pending = GroupAggregateDeliveryStatusValues.Pending;
        return _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var rows = await conn.Table<GroupLocalMessageEntity>()
                .Where(m =>
                    m.UserId == userId &&
                    m.IsOutgoing &&
                    m.DeliveryStatus == pending)
                .ToListAsync()
                .ConfigureAwait(false);
            return (IReadOnlyList<GroupLocalMessageEntity>)rows
                .Where(m => m.NextAttemptUtcTicks <= now)
                .OrderBy(m => m.NextAttemptUtcTicks)
                .Take(maxRows)
                .ToList();
        });
    }

    /// <summary>
    /// True when a MessengerServer CR target is still Pending/Failed, or an outgoing
    /// local message is still in flight (Pending/Sent). Peer-kind outbox placeholders
    /// and terminal Failed messages do not pin the sync UI.
    /// </summary>
    public Task<bool> IsGroupSyncIncompleteAsync(int userId, string groupId, CancellationToken ct = default)
    {
        var sent = (int)GroupCrOutboxTargetStatus.Sent;
        var pendingMsg = GroupAggregateDeliveryStatusValues.Pending;
        var sentMsg = GroupAggregateDeliveryStatusValues.Sent;
        var messengerServer = GroupCrOutboxTargetKind.MessengerServer;
        return _db.ReadAsync(async conn =>
        {
            ct.ThrowIfCancellationRequested();
            var outboxes = await conn.Table<GroupCrOutboxEntity>()
                .Where(o => o.UserId == userId && o.GroupId == groupId)
                .ToListAsync()
                .ConfigureAwait(false);
            foreach (var outbox in outboxes)
            {
                var targets = await conn.Table<GroupCrOutboxTargetEntity>()
                    .Where(t => t.OutboxId == outbox.OutboxId)
                    .ToListAsync()
                    .ConfigureAwait(false);
                var serverTargets = targets
                    .Where(t => string.Equals(t.TargetKind, messengerServer, StringComparison.Ordinal))
                    .ToList();
                // Local-only outbox (no servers yet) is complete for UI purposes.
                if (serverTargets.Count == 0)
                    continue;
                if (serverTargets.Any(t => t.Status != sent))
                    return true;
            }

            var messages = await conn.Table<GroupLocalMessageEntity>()
                .Where(m => m.UserId == userId && m.GroupId == groupId && m.IsOutgoing)
                .ToListAsync()
                .ConfigureAwait(false);
            return messages.Any(m =>
                m.DeliveryStatus == pendingMsg || m.DeliveryStatus == sentMsg);
        });
    }
}

/// <summary>
/// Numeric values for <c>GroupLocalMessageEntity.DeliveryStatus</c> (mirrors TorgLink aggregate enum).
/// Kept here so Client does not reference the TorgLink assembly.
/// </summary>
internal static class GroupAggregateDeliveryStatusValues
{
    public const int Pending = 0;
    public const int Sent = 1;
    public const int Delivered = 2;
    public const int Failed = 3;
}
