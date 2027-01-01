using ShortP2P.Auth;
using ShortP2P.Client.Services.MessengerServers;
using ShortP2P.MessengerServer.Contracts.Dtos.Calls;

namespace ShortP2P.MauiApp.Voice;

/// <summary>A server that has both the peer online and a fresh relay-capacity snapshot.</summary>
public sealed record VoiceCallServerCandidate(
    MessengerServerConnection Connection,
    ServerRelayCapacityResponse Capacity);

/// <summary>An invite seen by the callee, tied to the server connection that delivered it.</summary>
public sealed record IncomingVoiceCall(
    CallInviteDto Invite,
    MessengerServerConnection Connection);

/// <summary>
///     Device-side call coordination for the experimental server-relay slice.
///     The caller selects a common server by free relay capacity; the callee accepts on the same server.
///     P2P is intentionally not implemented in this first slice.
/// </summary>
public sealed class VoiceCallCoordinator(
    MessengerServerManager servers,
    AuthService auth)
{
    public async Task<IReadOnlyList<VoiceCallServerCandidate>> GetServerCandidatesAsync(
        string targetNetworkId,
        CancellationToken cancellationToken = default)
    {
        var target = targetNetworkId.Trim();
        var connections = await servers.EnsureAllActiveReadyAsync(cancellationToken).ConfigureAwait(false);
        var candidates = new List<VoiceCallServerCandidate>();

        foreach (var connection in connections)
        {
            try
            {
                var clients = await connection.Api.GetClientsAsync(cancellationToken).ConfigureAwait(false);
                if (!clients.Any(c => c.IsOnline &&
                                      string.Equals(c.NetworkId, target, StringComparison.Ordinal)))
                    continue;

                var capacity = await connection.Api.GetRelayCapacityAsync(cancellationToken).ConfigureAwait(false);
                if (capacity.FreeRelays <= 0 || capacity.ExpiresAtUtc <= DateTime.UtcNow)
                    continue;

                candidates.Add(new VoiceCallServerCandidate(connection, capacity));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // A server that cannot report presence or capacity is not a candidate for this call.
            }
        }

        return candidates
            .OrderByDescending(c => c.Capacity.FreeRelays)
            .ThenByDescending(c => c.Connection.Entity.TrustRating)
            .ThenBy(c => c.Connection.Entity.Id)
            .ToArray();
    }

    public async Task<IncomingVoiceCall?> PollIncomingAsync(
        string peerNetworkId,
        CancellationToken cancellationToken = default)
    {
        var connections = await servers.EnsureAllActiveReadyAsync(cancellationToken).ConfigureAwait(false);
        var peer = peerNetworkId.Trim();

        foreach (var connection in connections)
        {
            try
            {
                var invites = await connection.Api.GetPendingCallsAsync(cancellationToken).ConfigureAwait(false);
                var invite = invites
                    .Where(i => string.Equals(i.CallerNetworkId, peer, StringComparison.Ordinal))
                    .OrderBy(i => i.CreatedAtUtc)
                    .FirstOrDefault();
                if (invite is not null)
                    return new IncomingVoiceCall(invite, connection);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Keep polling other servers; one failed server must not block an invite.
            }
        }

        return null;
    }

    public async Task<CallStateResponse> InviteAsync(
        VoiceCallServerCandidate candidate,
        CallInviteRequest request,
        CancellationToken cancellationToken = default)
    {
        return await candidate.Connection.Api.InviteCallAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CallStateResponse> AcceptAsync(
        IncomingVoiceCall incoming,
        CancellationToken cancellationToken = default)
    {
        return await incoming.Connection.Api
            .AcceptCallAsync(new CallAcceptRequest { CallId = incoming.Invite.CallId }, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<CallStateResponse> RejectAsync(
        IncomingVoiceCall incoming,
        string reason,
        CancellationToken cancellationToken = default)
    {
        return await incoming.Connection.Api
            .RejectCallAsync(new CallRejectRequest { CallId = incoming.Invite.CallId, Reason = reason }, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<CallStateResponse> GetStateAsync(
        MessengerServerConnection connection,
        string callId,
        CancellationToken cancellationToken = default)
    {
        return await connection.Api.GetCallStateAsync(callId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CallStateResponse> EndAsync(
        MessengerServerConnection connection,
        string callId,
        CancellationToken cancellationToken = default)
    {
        return await connection.Api.EndCallAsync(callId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CallStateResponse> ChangeRateAsync(
        MessengerServerConnection connection,
        string callId,
        int generation,
        int bitrateKbps,
        CancellationToken cancellationToken = default)
    {
        return await connection.Api.ChangeCallRateAsync(new CallRateChangeRequest
        {
            CallId = callId,
            Generation = generation,
            BitrateKbps = bitrateKbps
        }, cancellationToken).ConfigureAwait(false);
    }

    public string CurrentNetworkId => auth.CurrentUser?.NetworkIdShort ?? "";
}
