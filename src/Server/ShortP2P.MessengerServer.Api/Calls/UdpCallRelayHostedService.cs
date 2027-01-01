using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;

namespace ShortP2P.MessengerServer.Api.Calls;

/// <summary>Experimental UDP relay loop; forwards encrypted/opaque payloads without storing them.</summary>
public sealed class UdpCallRelayHostedService(
    IOptions<CallOptions> options,
    CallRelayHub relayHub,
    ILogger<UdpCallRelayHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var cfg = options.Value;
        if (!cfg.Enabled || cfg.RelayUdpPort <= 0)
            return;

        UdpClient udp;
        try
        {
            udp = new UdpClient(new IPEndPoint(IPAddress.Any, cfg.RelayUdpPort));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Voice relay could not bind UDP port {Port}", cfg.RelayUdpPort);
            return;
        }

        using (udp)
        {
            logger.LogInformation("Voice relay listening on UDP {Port}", cfg.RelayUdpPort);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var received = await udp.ReceiveAsync(stoppingToken).ConfigureAwait(false);
                    if (relayHub.TryForward(received.Buffer, received.RemoteEndPoint, out var payload, out var target))
                        await udp.SendAsync(payload, target, stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogDebug(ex, "Voice relay datagram failed");
                }
            }
        }
    }
}
