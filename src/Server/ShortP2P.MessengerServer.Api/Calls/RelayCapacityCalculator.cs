using ShortP2P.MessengerServer.Contracts.Dtos.Calls;

namespace ShortP2P.MessengerServer.Api.Calls;

/// <summary>
///     Computes the relay capacity snapshot. One relay unit is one complete maximum-profile call;
///     the 0.8 safety factor applies only to the throughput-derived cap.
/// </summary>
public static class RelayCapacityCalculator
{
    public static ServerRelayCapacityResponse Compute(CallOptions options, int reservedRelays, DateTime now)
    {
        var byThroughput = 0;
        if (options.Enabled && options.RelayUdpPort > 0)
        {
            var limits = new[]
            {
                Divide(options.MaxIngressKbps, options.PerRelayIngressKbps),
                Divide(options.MaxEgressKbps, options.PerRelayEgressKbps),
                Divide(options.MaxIngressPps, options.PerRelayIngressPps),
                Divide(options.MaxEgressPps, options.PerRelayEgressPps)
            };
            byThroughput = limits.Min();
        }

        var maxRelays = options.Enabled
            ? Math.Max(0, Math.Min(options.MaxRelaysInSettings, (int)Math.Floor(0.8 * byThroughput)))
            : 0;
        var reserved = Math.Max(0, reservedRelays);
        var free = Math.Max(0, maxRelays - reserved);

        return new ServerRelayCapacityResponse
        {
            MaxRelaysInSettings = Math.Max(0, options.MaxRelaysInSettings),
            MaxRelaysByThroughput = byThroughput,
            MaxRelays = maxRelays,
            ReservedRelays = reserved,
            FreeRelays = free,
            MaxIngressKbps = options.MaxIngressKbps,
            MaxEgressKbps = options.MaxEgressKbps,
            MaxIngressPps = options.MaxIngressPps,
            MaxEgressPps = options.MaxEgressPps,
            MeasuredAtUtc = now,
            ExpiresAtUtc = now.AddSeconds(Math.Max(1, options.CapacityTtlSeconds))
        };
    }

    private static int Divide(int limit, int perRelay)
    {
        if (limit <= 0 || perRelay <= 0)
            return 0;
        return limit / perRelay;
    }
}
