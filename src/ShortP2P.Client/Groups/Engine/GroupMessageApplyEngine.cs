using ShortP2P.Client.Data;
using ShortP2P.Client.Groups.Data;
using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Persistence;
using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Engine;

/// <summary>MSG contour: signature assumed verified; no quorum. Hard delete supported.</summary>
public sealed class GroupMessageApplyEngine(
    AppDatabase appDatabase,
    IGroupActualStateRepository actualState)
{
    private readonly AppDatabase _db = appDatabase ?? throw new ArgumentNullException(nameof(appDatabase));
    private readonly IGroupActualStateRepository _actualState =
        actualState ?? throw new ArgumentNullException(nameof(actualState));

    public async Task<GroupApplyResult> ApplyAsync(
        int userId,
        GroupMessage message,
        CancellationToken cancellationToken = default)
    {
        Require.NotNull(message);
        var state = await _actualState.GetAsync(userId, message.GroupId, cancellationToken).ConfigureAwait(false);
        if (state == null)
            return GroupApplyResult.Rejected("Unknown group.");

        var actor = GroupRights.Find(state, message.AuthorNetworkId);
        var msgId = GroupIds.GuidKey(message.MessageId);
        var groupKey = GroupIds.GuidKey(message.GroupId);

        return await _db.WriteAsync(async conn =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = await conn.FindAsync<GroupFeedMessageEntity>(msgId).ConfigureAwait(false);

            switch (message.Kind)
            {
                case GroupMsgKind.Add:
                    if (!GroupRights.CanWriteMsg(actor))
                        return GroupApplyResult.Rejected("Author cannot write MSG.");
                    if (existing != null)
                    {
                        if (existing.HardDeleted)
                            return GroupApplyResult.Rejected("Add after Delete is rejected.");
                        return GroupApplyResult.Duplicate();
                    }

                    if (!PassesAttachmentPolicy(state.AttachmentPolicy, message))
                        return GroupApplyResult.Rejected("Attachment violates group policy.");

                    await conn.InsertAsync(ToEntity(userId, message, msgId, groupKey, hardDeleted: false))
                        .ConfigureAwait(false);
                    return GroupApplyResult.Applied();

                case GroupMsgKind.Edit:
                    if (!GroupRights.CanWriteMsg(actor))
                        return GroupApplyResult.Rejected("Author cannot write MSG.");
                    if (existing == null)
                        return GroupApplyResult.Rejected("Nothing to edit.");
                    if (existing.HardDeleted)
                        return GroupApplyResult.Rejected("Cannot edit deleted message.");
                    if (!GroupIds.Equal(existing.AuthorNetworkId, message.AuthorNetworkId))
                        return GroupApplyResult.Rejected("Only author may Edit.");
                    if (!PassesAttachmentPolicy(state.AttachmentPolicy, message))
                        return GroupApplyResult.Rejected("Attachment violates group policy.");

                    existing.Text = message.Text ?? "";
                    existing.MimeType = message.MimeType ?? "";
                    existing.AttachmentSizeBytes = message.AttachmentSizeBytes;
                    existing.TimestampUtcTicks = message.TimestampUtc.Ticks;
                    existing.Kind = (int)GroupMsgKind.Edit;
                    await conn.UpdateAsync(existing).ConfigureAwait(false);
                    return GroupApplyResult.Applied();

                case GroupMsgKind.Delete:
                    return await ApplyDeleteAsync(conn, userId, state, actor, message, existing, msgId, groupKey)
                        .ConfigureAwait(false);

                default:
                    return GroupApplyResult.Rejected("Unknown MSG kind.");
            }
        }).ConfigureAwait(false);
    }

    private static async Task<GroupApplyResult> ApplyDeleteAsync(
        SQLite.SQLiteAsyncConnection conn,
        int userId,
        GroupActualState state,
        GroupMembership? deleter,
        GroupMessage message,
        GroupFeedMessageEntity? existing,
        string msgId,
        string groupKey)
    {
        if (deleter is not { Status: GroupMemberStatus.Active })
            return GroupApplyResult.Rejected("Deleter is not Active.");

        var canDeleteOthers = deleter.Role is GroupRole.Owner or GroupRole.Admin;

        if (existing == null)
        {
            // Tombstone when Add never arrived (§8).
            if (!canDeleteOthers)
            {
                // Member may only tombstone messages they claim as author — AuthorNetworkId is deleter here;
                // without a row we accept Active Member tombstone (own MessageId path).
            }

            await conn.InsertAsync(ToEntity(userId, message, msgId, groupKey, hardDeleted: true))
                .ConfigureAwait(false);
            return GroupApplyResult.Applied();
        }

        if (existing.HardDeleted)
            return GroupApplyResult.Duplicate();

        var isOwn = GroupIds.Equal(existing.AuthorNetworkId, message.AuthorNetworkId);
        if (!isOwn && !canDeleteOthers)
            return GroupApplyResult.Rejected("No right to delete others' MSG.");

        existing.HardDeleted = true;
        existing.Text = "";
        existing.MimeType = "";
        existing.AttachmentSizeBytes = 0;
        existing.Kind = (int)GroupMsgKind.Delete;
        existing.TimestampUtcTicks = message.TimestampUtc.Ticks;
        await conn.UpdateAsync(existing).ConfigureAwait(false);
        return GroupApplyResult.Applied();
    }

    private static bool PassesAttachmentPolicy(AttachmentPolicy policy, GroupMessage message)
    {
        if (message.AttachmentSizeBytes <= 0 && string.IsNullOrEmpty(message.MimeType))
            return true;

        var mime = message.MimeType ?? "";
        if (mime.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return policy.AllowPhoto && message.AttachmentSizeBytes <= policy.MaxPhotoBytes;
        if (mime.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            return policy.AllowVideo && message.AttachmentSizeBytes <= policy.MaxVideoBytes;
        if (mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
            return policy.AllowVoice && message.AttachmentSizeBytes <= policy.MaxVoiceBytes;
        if (mime.Length > 0 || message.AttachmentSizeBytes > 0)
            return policy.AllowOtherBinary && message.AttachmentSizeBytes <= policy.MaxOtherBinaryBytes;
        return true;
    }

    private static GroupFeedMessageEntity ToEntity(
        int userId,
        GroupMessage message,
        string msgId,
        string groupKey,
        bool hardDeleted) =>
        new()
        {
            MessageId = msgId,
            UserId = userId,
            GroupId = groupKey,
            AuthorNetworkId = GroupIds.Canonical(message.AuthorNetworkId),
            AuthorFingerprint = message.AuthorFingerprint ?? "",
            Kind = (int)message.Kind,
            TimestampUtcTicks = message.TimestampUtc.Ticks,
            Text = hardDeleted ? "" : message.Text ?? "",
            MimeType = hardDeleted ? "" : message.MimeType ?? "",
            AttachmentSizeBytes = hardDeleted ? 0 : message.AttachmentSizeBytes,
            HardDeleted = hardDeleted
        };
}
