using System.Net;
using Microsoft.Extensions.Options;
using ShortP2P.MessengerServer.Api.Calls;
using ShortP2P.MessengerServer.Contracts.Dtos.Calls;
using ShortP2P.MessengerServer.Tests.Fakes;
using ShortP2P.MessengerServer.UseCases;

namespace ShortP2P.MessengerServer.Tests.Calls;

public class RelayCapacityCalculatorTests
{
    private static CallOptions CreateOptions(int setting = 100, int maxKbps = 1000, int maxPps = 1000) => new()
    {
        Enabled = true,
        RelayUdpPort = 17600,
        MaxRelaysInSettings = setting,
        MaxIngressKbps = maxKbps,
        MaxEgressKbps = maxKbps,
        MaxIngressPps = maxPps,
        MaxEgressPps = maxPps,
        PerRelayIngressKbps = 46,
        PerRelayEgressKbps = 46,
        PerRelayIngressPps = 50,
        PerRelayEgressPps = 50
    };

    [Fact]
    public void UsesWorstBottleneckAndSafetyFactor()
    {
        var now = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var capacity = RelayCapacityCalculator.Compute(CreateOptions(), reservedRelays: 0, now);

        // bandwidth: 1000/46 = 21; pps: 1000/50 = 20; floor(0.8 * 20) = 16.
        Assert.Equal(20, capacity.MaxRelaysByThroughput);
        Assert.Equal(16, capacity.MaxRelays);
        Assert.Equal(16, capacity.FreeRelays);
        Assert.Equal(now.AddSeconds(10), capacity.ExpiresAtUtc);
    }

    [Fact]
    public void SettingCapWinsAndReservedReducesFree()
    {
        var now = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var capacity = RelayCapacityCalculator.Compute(CreateOptions(setting: 5), reservedRelays: 2, now);

        Assert.Equal(5, capacity.MaxRelays);
        Assert.Equal(2, capacity.ReservedRelays);
        Assert.Equal(3, capacity.FreeRelays);
    }

    [Fact]
    public void DisabledRelayHasZeroCapacity()
    {
        var options = CreateOptions();
        options.Enabled = false;
        var capacity = RelayCapacityCalculator.Compute(options, 0, DateTime.UtcNow);

        Assert.Equal(0, capacity.MaxRelays);
        Assert.Equal(0, capacity.FreeRelays);
    }
}

public class CallServiceTests
{
    private static CallOptions CreateOptions(int maxRelays = 10) => new()
    {
        Enabled = true,
        RelayUdpPort = 17600,
        AdvertisedHost = "127.0.0.1",
        MaxRelaysInSettings = maxRelays,
        MaxIngressKbps = 100_000,
        MaxEgressKbps = 100_000,
        MaxIngressPps = 20_000,
        MaxEgressPps = 20_000,
        PerRelayIngressKbps = 46,
        PerRelayEgressKbps = 46,
        PerRelayIngressPps = 50,
        PerRelayEgressPps = 50
    };

    private static (CallService Service, CallRelayHub Hub, FakeClock Clock) Create(int maxRelays = 10)
    {
        var clock = new FakeClock(TestHarness.T0);
        var hub = new CallRelayHub();
        var service = new CallService(Options.Create(CreateOptions(maxRelays)), hub, clock);
        return (service, hub, clock);
    }

    private static CallInviteRequest Invite(string callId = "call-1") => new()
    {
        CallId = callId,
        TargetNetworkId = "bob",
        Mode = CallMode.Server,
        RatePolicy = CallRatePolicy.Dynamic,
        BitrateKbps = 8,
        FrameMs = 60
    };

    [Fact]
    public void InviteAcceptAndEndReserveThenReleaseRelay()
    {
        var (service, _, clock) = Create(maxRelays: 1);

        var invited = service.Invite("alice", Invite());
        Assert.Equal(CallState.Invited, invited.State);
        Assert.Null(invited.Relay);
        Assert.Single(service.GetPendingInvites("bob"));

        var accepted = service.Accept("bob", new CallAcceptRequest { CallId = "call-1" });
        Assert.Equal(CallState.Accepted, accepted.State);
        Assert.NotNull(accepted.Relay);
        Assert.Equal(1, accepted.Relay!.Slot);
        Assert.Equal(0, service.GetCapacity().FreeRelays);
        Assert.False(service.GetCapacity().ReservedRelays == 0);

        var callerState = service.GetState("alice", "call-1");
        Assert.Equal(0, callerState.Relay!.Slot);
        Assert.Equal(accepted.Relay.TokenHex, callerState.Relay.TokenHex);

        var ended = service.End("alice", "call-1");
        Assert.Equal(CallState.Ended, ended.State);
        Assert.Equal(1, service.GetCapacity().FreeRelays);
        clock.Advance(TimeSpan.FromSeconds(31));
        service.CleanupExpired();
        Assert.Throws<UseCaseException>(() => service.GetState("alice", "call-1"));
    }

    [Fact]
    public void SecondAcceptFailsWhenNoRelayRemains()
    {
        var (service, _, _) = Create(maxRelays: 1);
        service.Invite("alice", Invite("call-1"));
        service.Invite("carol", new CallInviteRequest
        {
            CallId = "call-2",
            TargetNetworkId = "dave",
            Mode = CallMode.Server,
            RatePolicy = CallRatePolicy.Dynamic,
            BitrateKbps = 8,
            FrameMs = 60
        });

        service.Accept("bob", new CallAcceptRequest { CallId = "call-1" });
        var failed = service.Accept("dave", new CallAcceptRequest { CallId = "call-2" });

        Assert.Equal(CallState.Failed, failed.State);
        Assert.Null(failed.Relay);
        Assert.Equal(0, service.GetCapacity().FreeRelays);
    }

    [Fact]
    public void RateChangeRequiresCurrentGenerationAndValidBounds()
    {
        var (service, _, _) = Create();
        service.Invite("alice", Invite());
        service.Accept("bob", new CallAcceptRequest { CallId = "call-1" });
        var accepted = service.GetState("alice", "call-1");

        var changed = service.ChangeRate("alice", new CallRateChangeRequest
        {
            CallId = "call-1",
            Generation = accepted.Generation,
            BitrateKbps = 10
        });
        Assert.Equal(10, changed.BitrateKbps);
        Assert.Equal(accepted.Generation + 1, changed.Generation);

        Assert.Throws<UseCaseException>(() => service.ChangeRate("bob", new CallRateChangeRequest
        {
            CallId = "call-1",
            Generation = accepted.Generation,
            BitrateKbps = 8
        }));

        Assert.Throws<UseCaseException>(() => service.ChangeRate("bob", new CallRateChangeRequest
        {
            CallId = "call-1",
            Generation = changed.Generation,
            BitrateKbps = 18
        }));
    }

    [Fact]
    public void UltraEconomyIsFixedAtSix()
    {
        var (service, _, _) = Create();
        service.Invite("alice", Invite());

        Assert.Throws<UseCaseException>(() => service.Invite("alice", new CallInviteRequest
        {
            CallId = "call-2",
            TargetNetworkId = "carol",
            Mode = CallMode.Server,
            RatePolicy = CallRatePolicy.UltraEconomy,
            BitrateKbps = 8,
            FrameMs = 60
        }));
    }

    [Fact]
    public void RecordingFlagsAreVisiblePerViewerAndClearOnEnd()
    {
        var (service, _, _) = Create();
        var invited = service.Invite("alice", new CallInviteRequest
        {
            CallId = "call-rec",
            TargetNetworkId = "bob",
            Mode = CallMode.Server,
            RatePolicy = CallRatePolicy.Dynamic,
            BitrateKbps = 8,
            FrameMs = 60,
            Recording = true
        });

        Assert.True(invited.RecordingByMe);
        Assert.False(invited.RecordingByPeer);
        Assert.True(Assert.Single(service.GetPendingInvites("bob")).Recording);

        var accepted = service.Accept("bob", new CallAcceptRequest { CallId = "call-rec" });
        Assert.False(accepted.RecordingByMe);
        Assert.True(accepted.RecordingByPeer);

        var bobStarted = service.SetRecording("bob", new CallRecordingRequest
        {
            CallId = "call-rec",
            Enabled = true
        });
        Assert.True(bobStarted.RecordingByMe);
        Assert.True(bobStarted.RecordingByPeer);

        var aliceState = service.GetState("alice", "call-rec");
        Assert.True(aliceState.RecordingByMe);
        Assert.True(aliceState.RecordingByPeer);

        var bobStopped = service.SetRecording("bob", new CallRecordingRequest
        {
            CallId = "call-rec",
            Enabled = false
        });
        Assert.False(bobStopped.RecordingByMe);
        Assert.True(bobStopped.RecordingByPeer);

        var ended = service.End("alice", "call-rec");
        Assert.False(ended.RecordingByMe);
        Assert.False(ended.RecordingByPeer);
        var bobEnded = service.GetState("bob", "call-rec");
        Assert.False(bobEnded.RecordingByMe);
        Assert.False(bobEnded.RecordingByPeer);
    }

    [Fact]
    public void RelayHubForwardsPayloadToOtherSlotOnly()
    {
        var hub = new CallRelayHub();
        var lease = hub.ReserveForCaller("call-1");
        var token = Convert.FromHexString(lease.TokenHex);
        var alice = new IPEndPoint(IPAddress.Loopback, 41000);
        var bob = new IPEndPoint(IPAddress.Loopback, 42000);

        var fromAlice = token.Concat(new byte[] { 0 }).Concat(new byte[] { 1, 2, 3 }).ToArray();
        Assert.False(hub.TryForward(fromAlice, alice, out _, out _));

        var fromBob = token.Concat(new byte[] { 1 }).Concat(new byte[] { 4, 5 }).ToArray();
        Assert.True(hub.TryForward(fromBob, bob, out var payload, out var target));
        Assert.Equal(alice, target);
        Assert.Equal(new byte[] { 4, 5 }, payload);

        var fromAliceAgain = token.Concat(new byte[] { 0 }).Concat(new byte[] { 6 }).ToArray();
        Assert.True(hub.TryForward(fromAliceAgain, alice, out payload, out target));
        Assert.Equal(bob, target);
        Assert.Equal(new byte[] { 6 }, payload);

        hub.Release(lease.TokenHex);
        Assert.False(hub.TryForward(fromAliceAgain, alice, out _, out _));
    }
}
