using Microsoft.Extensions.Options;
using ShortP2P.MessengerServer.Domain;
using ShortP2P.MessengerServer.UseCases.Abstractions;
using ShortP2P.MessengerServer.UseCases.Retention;

namespace ShortP2P.MessengerServer.UseCases.Inbox;

public sealed record PollInboxEventsQuery(
    string CallerNetworkId,
    string DeviceId,
    int? TimeoutSeconds);

public sealed record PollInboxEventsResult(
    IReadOnlyList<Message> Messages,
    IReadOnlyList<ChatRequest> ChatRequests,
    IReadOnlyList<ForwardEnvelope> Forwards);

public sealed class PollInboxEventsUseCase(
    IMessageRepository messages,
    IMessageCache messageCache,
    IMessageInboxRepository messageInbox,
    IMessageInboxCache messageInboxCache,
    IChatRequestRepository chatRequests,
    IForwardHub forwardHub,
    IInboxWaitService inboxWait,
    MessengerCacheOptions cacheOptions,
    IOptions<MessengerInboxOptions> inboxOptions,
    IClock clock)
{
    public async Task<PollInboxEventsResult> ExecuteAsync(
        PollInboxEventsQuery query,
        CancellationToken cancellationToken = default)
    {
        var caller = query.CallerNetworkId.Trim();
        var deviceId = query.DeviceId.Trim();
        var opts = inboxOptions.Value;
        var timeoutSeconds = query.TimeoutSeconds ?? opts.MaxPollTimeoutSeconds;
        var now = clock.UtcNow;
        var legacyCutoff = now - opts.MessageRetention;

        var snapshot = await ReadInboxAsync(caller, deviceId, now, legacyCutoff, cancellationToken)
            .ConfigureAwait(false);
        if (snapshot.Messages.Count > 0 || snapshot.ChatRequests.Count > 0 || snapshot.Forwards.Count > 0)
            return snapshot;

        await inboxWait
            .WaitAsync(caller, deviceId, TimeSpan.FromSeconds(timeoutSeconds), cancellationToken)
            .ConfigureAwait(false);

        return await ReadInboxAsync(caller, deviceId, clock.UtcNow, legacyCutoff, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<PollInboxEventsResult> ReadInboxAsync(
        string caller,
        string deviceId,
        DateTime nowUtc,
        DateTime legacyCutoffUtc,
        CancellationToken cancellationToken)
    {
        var opts = inboxOptions.Value;
        var messageList = await ListMessagesForDeviceAsync(caller, deviceId, cancellationToken).ConfigureAwait(false);
        messageList = messageList
            .Where(m => RetentionPolicy.IsWithinRetention(m, nowUtc, opts))
            .Select(m => new Message
            {
                MessageId = m.MessageId,
                SrcNetworkId = m.SrcNetworkId,
                // Each inbox row is addressed to the polling NetworkId, even when the
                // stored message has a multi-target expand list (TRL-107 group fan-out).
                TgtNetworkId = caller,
                TgtNetworkIds = m.TgtNetworkIds,
                CreatedUtc = m.CreatedUtc,
                UpdatedUtc = m.UpdatedUtc,
                EncryptedDataBase64 = m.EncryptedDataBase64,
                RetentionClass = m.RetentionClass,
                GroupId = m.GroupId
            })
            .ToArray();

        var requests = await chatRequests
            .TakeForDeviceAsync(caller, deviceId, cancellationToken)
            .ConfigureAwait(false);
        requests = [.. requests.Where(r => r.CreatedAtUtc >= legacyCutoffUtc)];

        var now = clock.UtcNow;
        forwardHub.PurgeExpired(now);
        var forwards = forwardHub.TakeForTarget(caller, now);

        return new PollInboxEventsResult(messageList, requests, forwards);
    }

    private async Task<IReadOnlyList<Message>> ListMessagesForDeviceAsync(
        string caller,
        string deviceId,
        CancellationToken cancellationToken)
    {
        if (cacheOptions.RepositoryEnabled)
        {
            var fromRepo = await StorageAccess
                .TryListAsync(
                    () => messageInbox.ListMessagesForDeviceAsync(caller, deviceId, cancellationToken),
                    cancellationToken)
                .ConfigureAwait(false);
            if (fromRepo.Count > 0)
                return fromRepo;
        }

        if (cacheOptions.CacheEnabled)
        {
            var ids = await StorageAccess
                .TryListAsync(
                    () => messageInboxCache.ListMessageIdsForDeviceAsync(caller, deviceId, cancellationToken),
                    cancellationToken)
                .ConfigureAwait(false);
            if (ids.Count == 0)
                return [];

            var list = new List<Message>(ids.Count);
            foreach (var id in ids)
            {
                var msg = await StorageAccess
                    .TryGetAsync(() => messageCache.FindByIdAsync(id, cancellationToken), cancellationToken)
                    .ConfigureAwait(false);
                if (msg is null && cacheOptions.RepositoryEnabled)
                {
                    msg = await StorageAccess
                        .TryGetAsync(() => messages.FindByIdAsync(id, cancellationToken), cancellationToken)
                        .ConfigureAwait(false);
                }

                if (msg is not null)
                    list.Add(msg);
            }

            return list;
        }

        return [];
    }
}
