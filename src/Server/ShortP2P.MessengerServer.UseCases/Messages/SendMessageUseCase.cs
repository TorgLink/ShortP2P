using ShortP2P.MessengerServer.Contracts.Dtos;
using ShortP2P.MessengerServer.Domain;
using ShortP2P.MessengerServer.UseCases.Abstractions;
using ShortP2P.MessengerServer.UseCases.Inbox;
using ShortP2P.MessengerServer.UseCases.Retention;

namespace ShortP2P.MessengerServer.UseCases.Messages;

public sealed class SendMessageUseCase(
    IMessageRepository messages,
    IMessageCache messageCache,
    MessengerCacheOptions options,
    DeviceFanoutService fanout,
    IInboxWaitService inboxWait,
    IGroupAdmissionStore? admissions = null)
{
    public async Task ExecuteAsync(SendMessageCommand command, CancellationToken cancellationToken = default)
    {
        var raw = command.Message ?? throw UseCaseException.Validation("Message is required.");

        var targets = NormalizeTargets(raw);
        if (targets.Count == 0)
            throw UseCaseException.Validation("At least one tgtNetworkId is required.");

        var groupId = string.IsNullOrWhiteSpace(raw.GroupId) ? null : raw.GroupId.Trim();
        if (groupId != null && admissions != null)
        {
            var admission = await admissions
                .GetAdmissionAsync(groupId, raw.SrcNetworkId.Trim(), cancellationToken)
                .ConfigureAwait(false);
            if (admission == null || admission.Status != GroupAdmissionStatusDto.Active)
                throw UseCaseException.Forbidden(
                    "Group put rejected: SrcNetworkId is not Active in the admission allowlist.");
        }

        var message = new Message
        {
            MessageId = raw.MessageId.Trim(),
            SrcNetworkId = raw.SrcNetworkId.Trim(),
            TgtNetworkId = targets[0],
            TgtNetworkIds = targets,
            CreatedUtc = raw.CreatedUtc,
            UpdatedUtc = raw.UpdatedUtc,
            EncryptedDataBase64 = raw.EncryptedDataBase64.Trim(),
            RetentionClass = RetentionPolicy.Normalize(raw.RetentionClass),
            GroupId = groupId
        };

        StorageAccess.EnsureAnyStoreEnabled(options);

        if (options.CacheEnabled)
        {
            var existingInCache = await StorageAccess
                .TryGetAsync(() => messageCache.FindByIdAsync(message.MessageId, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
            if (existingInCache is not null)
                return;
        }

        if (options.RepositoryEnabled)
        {
            var existingInRepo = await StorageAccess
                .TryGetAsync(() => messages.FindByIdAsync(message.MessageId, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
            if (existingInRepo is not null)
                return;
        }

        var writes = new List<Task<bool>>(2);
        if (options.CacheEnabled)
        {
            writes.Add(StorageAccess.TryWriteToCacheAsync(
                cacheEnabled: true,
                () => messageCache.IsWriteAvailable,
                () => messageCache.AddAsync(message, cancellationToken),
                cancellationToken));
        }

        if (options.RepositoryEnabled)
            writes.Add(StorageAccess.TryWriteAsync(() => messages.AddAsync(message, cancellationToken), cancellationToken));

        var results = await Task.WhenAll(writes).ConfigureAwait(false);
        if (!results.Any(ok => ok))
            throw UseCaseException.Unavailable("Failed to store message: cache and repository are unavailable.");

        await fanout.FanOutMessageAsync(message, cancellationToken).ConfigureAwait(false);
        foreach (var tgt in targets)
            inboxWait.Notify(tgt);
    }

    private static IReadOnlyList<string> NormalizeTargets(Message raw)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        var ordered = new List<string>();

        void Add(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;
            var trimmed = value.Trim();
            if (set.Add(trimmed))
                ordered.Add(trimmed);
        }

        if (raw.TgtNetworkIds is { Count: > 0 })
        {
            foreach (var id in raw.TgtNetworkIds)
                Add(id);
        }

        Add(raw.TgtNetworkId);
        return ordered;
    }
}
