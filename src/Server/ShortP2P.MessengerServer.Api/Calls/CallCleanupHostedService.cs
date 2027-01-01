namespace ShortP2P.MessengerServer.Api.Calls;

/// <summary>Expires unanswered invites and releases stale in-memory relay reservations.</summary>
public sealed class CallCleanupHostedService(
    CallService calls,
    ILogger<CallCleanupHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                calls.CleanupExpired();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Voice-call cleanup failed");
            }
        }
    }
}
