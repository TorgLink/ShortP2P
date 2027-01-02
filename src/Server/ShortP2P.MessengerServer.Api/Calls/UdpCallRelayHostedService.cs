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
            logger.LogInformation(
                "Voice relay listening on UDP {Port}; advertised relay host={AdvertisedHost}",
                cfg.RelayUdpPort,
                cfg.AdvertisedHost);
            if (IPAddress.TryParse(cfg.AdvertisedHost, out var advertised) && IPAddress.IsLoopback(advertised))
            {
                logger.LogWarning(
                    "Calls:AdvertisedHost is loopback ({AdvertisedHost}). Remote clients will send UDP to themselves " +
                    "instead of this server; set Calls:AdvertisedHost to a LAN/reachable address.",
                    cfg.AdvertisedHost);
            }

            long receivedCount = 0;
            long forwardedCount = 0;
            long droppedCount = 0;
            long receiveErrorCount = 0;
            var dropReasons = new Dictionary<string, long>(StringComparer.Ordinal);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var received = await udp.ReceiveAsync(stoppingToken).ConfigureAwait(false);
                    receivedCount++;
                    if (receivedCount == 1)
                    {
                        logger.LogInformation(
                            "Voice relay first datagram from {Remote} bytes={Bytes}",
                            received.RemoteEndPoint,
                            received.Buffer.Length);
                    }

                    if (relayHub.TryForward(received.Buffer, received.RemoteEndPoint, out var payload, out var target, out var reason))
                    {
                        forwardedCount++;
                        if (forwardedCount == 1)
                        {
                            logger.LogInformation(
                                "Voice relay first forward from {Remote} to {Target} payloadBytes={PayloadBytes}",
                                received.RemoteEndPoint,
                                target,
                                payload.Length);
                        }
                        else if (forwardedCount % 50 == 0)
                        {
                            logger.LogInformation(
                                "Voice relay forwarded {Forwarded} packets (received={Received}, dropped={Dropped})",
                                forwardedCount,
                                receivedCount,
                                droppedCount);
                        }

                        try
                        {
                            await udp.SendAsync(payload, target, stoppingToken).ConfigureAwait(false);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            if (forwardedCount <= 3 || forwardedCount % 100 == 0)
                            {
                                logger.LogWarning(
                                    ex,
                                    "Voice relay send failed target={Target} attempted={Forwarded}",
                                    target,
                                    forwardedCount);
                            }
                        }
                    }
                    else
                    {
                        droppedCount++;
                        dropReasons.TryGetValue(reason, out var reasonCount);
                        dropReasons[reason] = ++reasonCount;
                        if (reasonCount <= 3 || reasonCount % 100 == 0)
                        {
                            logger.LogInformation(
                                "Voice relay dropped datagram reason={Reason} from {Remote} bytes={Bytes} " +
                                "(reasonCount={ReasonCount}, dropped={Dropped})",
                                reason,
                                received.RemoteEndPoint,
                                received.Buffer.Length,
                                reasonCount,
                                droppedCount);
                        }
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    receiveErrorCount++;
                    if (receiveErrorCount <= 3 || receiveErrorCount % 100 == 0)
                        logger.LogWarning(ex, "Voice relay receive failed count={Count}", receiveErrorCount);
                }
            }

            logger.LogInformation(
                "Voice relay stopped: received={Received}, forwarded={Forwarded}, dropped={Dropped}, errors={Errors}",
                receivedCount,
                forwardedCount,
                droppedCount,
                receiveErrorCount);
        }
    }
}
