using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using ShortP2P.MessengerServer.Contracts.Dtos.Calls;
using ShortP2P.MessengerServer.UseCases;
using ShortP2P.MessengerServer.UseCases.Abstractions;

namespace ShortP2P.MessengerServer.Api.Calls;

/// <summary>
///     In-memory experimental call signaling and relay reservation. No call/subscriber data is persisted.
///     The service is deliberately a prototype coordinator for the server-relay slice.
/// </summary>
public sealed class CallService(
    IOptions<CallOptions> options,
    CallRelayHub relayHub,
    IClock clock,
    ILogger<CallService>? logger = null)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, CallSession> _sessions = new(StringComparer.Ordinal);
    private readonly CallOptions _options = options.Value;
    private readonly ILogger<CallService> _logger = logger ?? NullLogger<CallService>.Instance;
    private int _reservedRelays;

    public CallStateResponse Invite(string caller, CallInviteRequest request)
    {
        lock (_gate)
        {
            CleanupLocked();
            EnsureEnabled();
            ValidateInvite(request);
            if (!string.Equals(caller, caller.Trim(), StringComparison.Ordinal))
                caller = caller.Trim();
            var target = request.TargetNetworkId.Trim();
            if (string.Equals(caller, target, StringComparison.Ordinal))
                throw UseCaseException.Validation("A subscriber cannot call themselves.");
            if (request.Mode != CallMode.Server)
                throw UseCaseException.Unavailable("P2P calls are not part of the server-relay prototype; use server mode.");
            if (_sessions.TryGetValue(request.CallId, out _))
                throw UseCaseException.Conflict("Call id already exists.");
            if (_sessions.Values.Any(s => IsLive(s) && Involves(s, caller) || IsLive(s) && Involves(s, target)))
                throw UseCaseException.Conflict("Caller or callee already has an active or pending call.");

            var now = clock.UtcNow;
            var session = new CallSession
            {
                CallId = request.CallId,
                Caller = caller,
                Callee = target,
                Mode = request.Mode,
                RatePolicy = request.RatePolicy,
                BitrateKbps = request.BitrateKbps,
                FrameMs = request.FrameMs,
                RecordingByCaller = request.Recording,
                State = CallState.Invited,
                Generation = 1,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            _sessions.Add(session.CallId, session);
            _logger.LogInformation(
                "Call invite call={CallId} caller={Caller} target={Target} rate={RatePolicy} bitrate={BitrateKbps} frameMs={FrameMs} recording={Recording}",
                session.CallId,
                ShortId(session.Caller),
                ShortId(session.Callee),
                session.RatePolicy,
                session.BitrateKbps,
                session.FrameMs,
                session.RecordingByCaller);
            return ToResponse(session, caller, now);
        }
    }

    public IReadOnlyList<CallInviteDto> GetPendingInvites(string callee)
    {
        lock (_gate)
        {
            CleanupLocked();
            var now = clock.UtcNow;
            return _sessions.Values
                .Where(s => s.State == CallState.Invited && string.Equals(s.Callee, callee, StringComparison.Ordinal))
                .OrderBy(s => s.CreatedAtUtc)
                .Select(s => new CallInviteDto
                {
                    CallId = s.CallId,
                    CallerNetworkId = s.Caller,
                    Mode = s.Mode,
                    RatePolicy = s.RatePolicy,
                    BitrateKbps = s.BitrateKbps,
                    FrameMs = s.FrameMs,
                    Recording = s.RecordingByCaller,
                    CreatedAtUtc = s.CreatedAtUtc
                })
                .ToArray();
        }
    }

    public CallStateResponse Accept(string caller, CallAcceptRequest request)
    {
        lock (_gate)
        {
            CleanupLocked();
            EnsureEnabled();
            var session = RequireSession(request.CallId);
            if (!string.Equals(session.Callee, caller, StringComparison.Ordinal))
                throw UseCaseException.Forbidden("Only the called subscriber can accept this call.");
            if (session.State != CallState.Invited)
                throw UseCaseException.Conflict("The invite is no longer pending.");

            var now = clock.UtcNow;
            var capacity = RelayCapacityCalculator.Compute(_options, _reservedRelays, now);
            if (capacity.FreeRelays <= 0)
            {
                session.State = CallState.Failed;
                session.Reason = "No free relay capacity on this server.";
                session.RecordingByCaller = false;
                session.RecordingByCallee = false;
                session.UpdatedAtUtc = now;
                _logger.LogWarning(
                    "Call accept failed call={CallId}: no free relay capacity (free={FreeRelays})",
                    session.CallId,
                    capacity.FreeRelays);
                return ToResponse(session, caller, now);
            }

            var lease = relayHub.ReserveForCaller(session.CallId);
            session.RelayTokenHex = lease.TokenHex;
            session.RelayHost = _options.AdvertisedHost;
            session.RelayPort = _options.RelayUdpPort;
            session.State = CallState.Accepted;
            session.Generation++;
            session.UpdatedAtUtc = now;
            _reservedRelays++;
            _logger.LogInformation(
                "Call accepted call={CallId} callee={Callee} relay={RelayHost}:{RelayPort} freeRelays={FreeRelays}",
                session.CallId,
                ShortId(session.Callee),
                session.RelayHost,
                session.RelayPort,
                capacity.FreeRelays);
            return ToResponse(session, caller, now);
        }
    }

    public CallStateResponse Reject(string caller, CallRejectRequest request)
    {
        lock (_gate)
        {
            CleanupLocked();
            var session = RequireSession(request.CallId);
            if (!string.Equals(session.Callee, caller, StringComparison.Ordinal))
                throw UseCaseException.Forbidden("Only the called subscriber can reject this call.");
            if (session.State == CallState.Invited)
            {
                session.State = CallState.Rejected;
                session.RecordingByCaller = false;
                session.RecordingByCallee = false;
                session.Reason = request.Reason?.Trim() is { Length: > 0 } reason ? reason : "Declined";
                session.UpdatedAtUtc = clock.UtcNow;
                _logger.LogInformation(
                    "Call rejected call={CallId} callee={Callee} reason={Reason}",
                    session.CallId,
                    ShortId(session.Callee),
                    session.Reason);
            }

            return ToResponse(session, caller, clock.UtcNow);
        }
    }

    public CallStateResponse GetState(string viewer, string callId)
    {
        lock (_gate)
        {
            CleanupLocked();
            var session = RequireSession(callId);
            if (!Involves(session, viewer))
                throw UseCaseException.Forbidden("Not a participant of this call.");
            return ToResponse(session, viewer, clock.UtcNow);
        }
    }

    public CallStateResponse End(string caller, string callId)
    {
        lock (_gate)
        {
            CleanupLocked();
            var session = RequireSession(callId);
            if (!Involves(session, caller))
                throw UseCaseException.Forbidden("Not a participant of this call.");
            if (session.State is CallState.Invited or CallState.Accepted)
            {
                ReleaseRelayLocked(session);
                session.RecordingByCaller = false;
                session.RecordingByCallee = false;
                session.State = CallState.Ended;
                session.UpdatedAtUtc = clock.UtcNow;
                _logger.LogInformation(
                    "Call ended call={CallId} by={By}",
                    session.CallId,
                    ShortId(caller));
            }

            return ToResponse(session, caller, clock.UtcNow);
        }
    }

    public CallStateResponse ChangeRate(string caller, CallRateChangeRequest request)
    {
        lock (_gate)
        {
            CleanupLocked();
            var session = RequireSession(request.CallId);
            if (!Involves(session, caller))
                throw UseCaseException.Forbidden("Not a participant of this call.");
            if (session.State != CallState.Accepted)
                throw UseCaseException.Conflict("The call is not active.");
            if (request.Generation != session.Generation)
                throw UseCaseException.Conflict("Rate generation is stale.");
            ValidateBitrate(session.RatePolicy, request.BitrateKbps);

            session.BitrateKbps = request.BitrateKbps;
            session.Generation++;
            session.UpdatedAtUtc = clock.UtcNow;
            _logger.LogInformation(
                "Call rate changed call={CallId} by={By} bitrate={BitrateKbps} generation={Generation}",
                session.CallId,
                ShortId(caller),
                session.BitrateKbps,
                session.Generation);
            return ToResponse(session, caller, clock.UtcNow);
        }
    }

    public ServerRelayCapacityResponse GetCapacity()
    {
        lock (_gate)
        {
            CleanupLocked();
            return RelayCapacityCalculator.Compute(_options, _reservedRelays, clock.UtcNow);
        }
    }

    public CallStateResponse SetRecording(string viewer, CallRecordingRequest request)
    {
        lock (_gate)
        {
            CleanupLocked();
            var session = RequireSession(request.CallId);
            var isCaller = string.Equals(session.Caller, viewer, StringComparison.Ordinal);
            if (!isCaller && !string.Equals(session.Callee, viewer, StringComparison.Ordinal))
                throw UseCaseException.Forbidden("Not a participant of this call.");
            // The caller may arm/disarm recording while the invite is ringing; the callee can change
            // its own recording only once the call is accepted.
            if (session.State != CallState.Accepted &&
                !(session.State == CallState.Invited && isCaller))
                throw UseCaseException.Conflict("The call is not active.");

            if (isCaller)
                session.RecordingByCaller = request.Enabled;
            else
                session.RecordingByCallee = request.Enabled;
            session.UpdatedAtUtc = clock.UtcNow;
            _logger.LogInformation(
                "Call recording changed call={CallId} by={By} enabled={Enabled}",
                session.CallId,
                ShortId(viewer),
                request.Enabled);
            return ToResponse(session, viewer, session.UpdatedAtUtc);
        }
    }

    public void CleanupExpired()
    {
        lock (_gate)
        {
            CleanupLocked();
        }
    }

    private void CleanupLocked()
    {
        var now = clock.UtcNow;
        var inviteTimeout = TimeSpan.FromSeconds(Math.Max(1, _options.InviteTimeoutSeconds));
        var endedRetention = TimeSpan.FromSeconds(Math.Max(1, _options.EndedRetentionSeconds));
        var maxDuration = TimeSpan.FromSeconds(Math.Max(1, _options.MaxCallDurationSeconds));
        var remove = new List<string>();

        foreach (var session in _sessions.Values)
        {
            if (session.State == CallState.Invited && now - session.UpdatedAtUtc > inviteTimeout)
            {
                _logger.LogInformation(
                    "Call invite expired call={CallId} caller={Caller} target={Target}",
                    session.CallId,
                    ShortId(session.Caller),
                    ShortId(session.Callee));
                remove.Add(session.CallId);
                continue;
            }

            if (session.State == CallState.Accepted && now - session.CreatedAtUtc > maxDuration)
            {
                ReleaseRelayLocked(session);
                session.RecordingByCaller = false;
                session.RecordingByCallee = false;
                session.State = CallState.Ended;
                session.Reason = "Maximum call duration reached.";
                session.UpdatedAtUtc = now;
                _logger.LogInformation("Call ended call={CallId}: maximum duration reached", session.CallId);
            }

            if (session.State is CallState.Rejected or CallState.Ended or CallState.Failed &&
                now - session.UpdatedAtUtc > endedRetention)
            {
                ReleaseRelayLocked(session);
                remove.Add(session.CallId);
            }
        }

        foreach (var callId in remove)
        {
            if (_sessions.Remove(callId, out var removed))
                ReleaseRelayLocked(removed);
        }
    }

    private CallSession RequireSession(string callId)
    {
        if (string.IsNullOrWhiteSpace(callId) || !_sessions.TryGetValue(callId, out var session))
            throw UseCaseException.NotFound("Call not found.");
        return session;
    }

    private void EnsureEnabled()
    {
        if (!_options.Enabled)
            throw UseCaseException.Unavailable("Voice calls are disabled on this server.");
    }

    private static void ValidateInvite(CallInviteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CallId) || request.CallId.Length > 64)
            throw UseCaseException.Validation("Call id is required and must be at most 64 characters.");
        if (string.IsNullOrWhiteSpace(request.TargetNetworkId))
            throw UseCaseException.Validation("Target subscriber is required.");
        ValidateBitrate(request.RatePolicy, request.BitrateKbps);
        if (request.FrameMs is not (40 or 60))
            throw UseCaseException.Validation("Frame duration must be 40 or 60 ms.");
    }

    private static void ValidateBitrate(CallRatePolicy policy, int bitrateKbps)
    {
        if (policy == CallRatePolicy.UltraEconomy && bitrateKbps != 6)
            throw UseCaseException.Validation("UltraEconomy calls are fixed at 6 kbit/s.");
        if (bitrateKbps is < 6 or > 12)
            throw UseCaseException.Validation("Voice bitrate must be 6–12 kbit/s.");
    }

    private void ReleaseRelayLocked(CallSession session)
    {
        if (session.RelayTokenHex is not { Length: > 0 } token)
            return;
        relayHub.Release(token);
        session.RelayTokenHex = null;
        session.RelayHost = null;
        session.RelayPort = null;
        if (_reservedRelays > 0)
            _reservedRelays--;
    }

    private static bool Involves(CallSession session, string networkId) =>
        string.Equals(session.Caller, networkId, StringComparison.Ordinal) ||
        string.Equals(session.Callee, networkId, StringComparison.Ordinal);

    private static bool IsLive(CallSession session) =>
        session.State is CallState.Invited or CallState.Accepted;

    private static string ShortId(string value) =>
        value.Length <= 8 ? value : value[..8] + "…";

    private static CallStateResponse ToResponse(CallSession session, string viewer, DateTime now)
    {
        CallRelayInfo? relay = null;
        if (session.State == CallState.Accepted && session.RelayTokenHex is { Length: > 0 } token)
        {
            relay = new CallRelayInfo
            {
                Host = session.RelayHost ?? "",
                Port = session.RelayPort ?? 0,
                TokenHex = token,
                Slot = string.Equals(viewer, session.Caller, StringComparison.Ordinal) ? 0 : 1
            };
        }

        return new CallStateResponse
        {
            CallId = session.CallId,
            Mode = session.Mode,
            State = session.State,
            CallerNetworkId = session.Caller,
            CalleeNetworkId = session.Callee,
            RatePolicy = session.RatePolicy,
            BitrateKbps = session.BitrateKbps,
            FrameMs = session.FrameMs,
            Generation = session.Generation,
            Relay = relay,
            RecordingByMe = string.Equals(viewer, session.Caller, StringComparison.Ordinal)
                ? session.RecordingByCaller
                : session.RecordingByCallee,
            RecordingByPeer = string.Equals(viewer, session.Caller, StringComparison.Ordinal)
                ? session.RecordingByCallee
                : session.RecordingByCaller,
            Reason = session.Reason,
            UpdatedAtUtc = now
        };
    }

    private sealed class CallSession
    {
        public required string CallId { get; init; }
        public required string Caller { get; init; }
        public required string Callee { get; init; }
        public required CallMode Mode { get; init; }
        public required CallRatePolicy RatePolicy { get; init; }
        public required int BitrateKbps { get; set; }
        public required int FrameMs { get; init; }
        public CallState State { get; set; }
        public int Generation { get; set; }
        public string? RelayTokenHex { get; set; }
        public string? RelayHost { get; set; }
        public int? RelayPort { get; set; }
        public bool RecordingByCaller { get; set; }
        public bool RecordingByCallee { get; set; }
        public string? Reason { get; set; }
        public required DateTime CreatedAtUtc { get; init; }
        public DateTime UpdatedAtUtc { get; set; }
    }
}
