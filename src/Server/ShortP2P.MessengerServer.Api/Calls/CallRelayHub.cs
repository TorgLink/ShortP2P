using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;

namespace ShortP2P.MessengerServer.Api.Calls;

/// <summary>
///     In-memory UDP relay routing. A datagram starts with an 8-byte call token and a 1-byte participant slot;
///     the relay forwards the remaining bytes to the other slot. It never parses or buffers media payloads.
/// </summary>
public sealed class CallRelayHub
{
    public const int HeaderBytes = 9;

    private readonly ConcurrentDictionary<string, RelayAllocation> _allocations = new(StringComparer.Ordinal);

    public RelayLease ReserveForCaller(string callId)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var token = new byte[8];
            RandomNumberGenerator.Fill(token);
            var hex = Convert.ToHexString(token);
            var allocation = new RelayAllocation(callId);
            if (_allocations.TryAdd(hex, allocation))
                return new RelayLease(hex, 0);
        }

        throw new InvalidOperationException("Could not allocate a unique relay token.");
    }

    public void Release(string tokenHex) => _allocations.TryRemove(tokenHex, out _);

    /// <summary>Records the sender endpoint for its slot and returns the payload and the other participant endpoint.</summary>
    public bool TryForward(ReadOnlySpan<byte> datagram, IPEndPoint sender, out byte[] payload, out IPEndPoint target) =>
        TryForward(datagram, sender, out payload, out target, out _);

    /// <summary>
    ///     Same as <see cref="TryForward(ReadOnlySpan{byte}, IPEndPoint, out byte[], out IPEndPoint)" /> but also
    ///     reports why a datagram was dropped, for diagnostics.
    /// </summary>
    public bool TryForward(
        ReadOnlySpan<byte> datagram,
        IPEndPoint sender,
        out byte[] payload,
        out IPEndPoint target,
        out string dropReason)
    {
        payload = [];
        target = null!;
        if (datagram.Length <= HeaderBytes)
        {
            dropReason = "empty-payload";
            return false;
        }

        var tokenHex = Convert.ToHexString(datagram[..8]);
        var slot = datagram[8];
        if (slot > 1 || !_allocations.TryGetValue(tokenHex, out var allocation))
        {
            dropReason = "unknown-token-or-slot";
            return false;
        }

        IPEndPoint? peer;
        lock (allocation.Gate)
        {
            allocation.Endpoints[slot] = sender;
            peer = allocation.Endpoints[1 - slot];
        }

        if (peer is null)
        {
            dropReason = "peer-not-seen-yet";
            return false;
        }

        payload = datagram[HeaderBytes..].ToArray();
        target = peer;
        dropReason = "";
        return true;
    }

    private sealed class RelayAllocation(string callId)
    {
        public object Gate { get; } = new();
        public string CallId { get; } = callId;
        public IPEndPoint?[] Endpoints { get; } = new IPEndPoint?[2];
    }
}
