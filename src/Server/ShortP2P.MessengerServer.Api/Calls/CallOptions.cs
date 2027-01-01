namespace ShortP2P.MessengerServer.Api.Calls;

/// <summary>Configuration for the experimental server-relayed voice-call slice.</summary>
public sealed class CallOptions
{
    public const string Section = "Calls";

    /// <summary>When false, invites are refused and the relay socket is not started.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Host advertised to clients for the UDP relay. Use a reachable server address outside local dev.</summary>
    public string AdvertisedHost { get; set; } = "127.0.0.1";

    /// <summary>UDP port of the experimental media relay. 0 disables the relay socket.</summary>
    public int RelayUdpPort { get; set; } = 17600;

    /// <summary>Administrative relay cap. 0 disables relay while signaling may remain available.</summary>
    public int MaxRelaysInSettings { get; set; } = 100;

    public int MaxIngressKbps { get; set; } = 100_000;
    public int MaxEgressKbps { get; set; } = 100_000;
    public int MaxIngressPps { get; set; } = 20_000;
    public int MaxEgressPps { get; set; } = 20_000;

    /// <summary>Worst-case per-relay server traffic at 12 kbit/s per direction, 40 ms frame, including headers, QoS and relay header.</summary>
    public int PerRelayIngressKbps { get; set; } = 46;
    public int PerRelayEgressKbps { get; set; } = 46;

    /// <summary>Worst-case per-relay packet rate at 40 ms: two 25 pps streams in each direction.</summary>
    public int PerRelayIngressPps { get; set; } = 50;
    public int PerRelayEgressPps { get; set; } = 50;

    public int InviteTimeoutSeconds { get; set; } = 30;
    public int EndedRetentionSeconds { get; set; } = 30;
    public int MaxCallDurationSeconds { get; set; } = 14_400;
    public int CapacityTtlSeconds { get; set; } = 10;
}
