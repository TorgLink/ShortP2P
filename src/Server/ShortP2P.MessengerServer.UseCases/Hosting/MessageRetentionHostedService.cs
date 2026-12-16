using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShortP2P.MessengerServer.UseCases.Abstractions;

namespace ShortP2P.MessengerServer.UseCases.Hosting;

/// <summary>
/// Purges store-and-forward bodies by RetentionClass (State / Ephemeral) and legacy MessageRetention
/// for chat requests / bot relay. Never reads ciphertext.
/// </summary>
public sealed class MessageRetentionHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<MessengerInboxOptions> inboxOptions,
    IClock clock,
    ILogger<MessageRetentionHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PurgeOnceAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Message retention purge failed.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task PurgeOnceAsync(CancellationToken cancellationToken)
    {
        var opts = inboxOptions.Value;
        var now = clock.UtcNow;
        var legacyCutoff = now - opts.MessageRetention;
        var stateCutoff = now - opts.StateRetention;
        var ephemeralCutoff = now - opts.EphemeralRetention;

        await using var scope = scopeFactory.CreateAsyncScope();
        var messages = scope.ServiceProvider.GetService<IMessageRepository>();
        var chatRequests = scope.ServiceProvider.GetService<IChatRequestRepository>();
        var blobs = scope.ServiceProvider.GetService<IBlobRepository>();

        if (messages is not null)
        {
            await messages
                .RemoveExpiredByRetentionAsync(stateCutoff, ephemeralCutoff, cancellationToken)
                .ConfigureAwait(false);
        }

        if (chatRequests is not null)
            await chatRequests.RemoveOlderThanAsync(legacyCutoff, cancellationToken).ConfigureAwait(false);

        if (blobs is not null)
        {
            await blobs
                .RemoveExpiredByRetentionAsync(stateCutoff, ephemeralCutoff, cancellationToken)
                .ConfigureAwait(false);
        }

        var blobChunks = scope.ServiceProvider.GetService<IBlobChunkRepository>();
        if (blobChunks is not null)
        {
            await blobChunks
                .RemoveExpiredByRetentionAsync(stateCutoff, ephemeralCutoff, cancellationToken)
                .ConfigureAwait(false);
        }

        var botToClient = scope.ServiceProvider.GetService<IBotToClientMessageRepository>();
        if (botToClient is not null)
            await botToClient.RemoveOlderThanAsync(legacyCutoff, cancellationToken).ConfigureAwait(false);

        var clientToBot = scope.ServiceProvider.GetService<IClientToBotMessageRepository>();
        if (clientToBot is not null)
            await clientToBot.RemoveOlderThanAsync(legacyCutoff, cancellationToken).ConfigureAwait(false);

        logger.LogDebug(
            "Retention purge completed. StateCutoff={StateCutoff:o}, EphemeralCutoff={EphemeralCutoff:o}, LegacyCutoff={LegacyCutoff:o}.",
            stateCutoff,
            ephemeralCutoff,
            legacyCutoff);
    }
}
