using System.Net;
using System.Net.Sockets;
using ShortP2P.MessengerServer.Contracts.Dtos.Calls;

namespace ShortP2P.MauiApp.Voice;

/// <summary>
///     Prototype UDP client for the server relay. Frames are [8-byte token][1-byte slot][Opus payload];
///     the relay strips the header and forwards the payload to the other participant.
/// </summary>
public sealed class VoiceCallMediaTransport : IAsyncDisposable
{
    private const int HeaderBytes = 9;

    private readonly UdpClient _udp = new(new IPEndPoint(IPAddress.Any, 0));
    private readonly byte[] _header = new byte[HeaderBytes];
    private readonly CancellationTokenSource _cts = new();
    private IPEndPoint? _relay;
    private Task? _receiveLoop;
    private Action<byte[]>? _onFrame;

    public void Start(CallRelayInfo relay, Action<byte[]> onFrame)
    {
        if (relay.Slot is < 0 or > 1)
            throw new ArgumentException("Relay slot must be 0 or 1.", nameof(relay));
        var token = Convert.FromHexString(relay.TokenHex);
        if (token.Length != 8)
            throw new ArgumentException("Relay token must be 8 bytes.", nameof(relay));
        if (!IPAddress.TryParse(relay.Host, out var host))
            throw new ArgumentException("Relay host is not an IP address.", nameof(relay));

        Buffer.BlockCopy(token, 0, _header, 0, 8);
        _header[8] = (byte)relay.Slot;
        _relay = new IPEndPoint(host, relay.Port);
        _onFrame = onFrame;
        _receiveLoop = ReceiveLoopAsync(_cts.Token);
    }

    public async Task SendFrameAsync(byte[] opusFrame, CancellationToken cancellationToken = default)
    {
        if (_relay is null || _onFrame is null || opusFrame.Length == 0)
            return;
        var datagram = new byte[HeaderBytes + opusFrame.Length];
        Buffer.BlockCopy(_header, 0, datagram, 0, HeaderBytes);
        Buffer.BlockCopy(opusFrame, 0, datagram, HeaderBytes, opusFrame.Length);
        await _udp.SendAsync(datagram, _relay, cancellationToken).ConfigureAwait(false);
    }

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var received = await _udp.ReceiveAsync(cancellationToken).ConfigureAwait(false);
                if (received.Buffer.Length > 0)
                    _onFrame?.Invoke(received.Buffer);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch
            {
                // A malformed/transient datagram must not stop the call.
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);
        if (_receiveLoop is not null)
        {
            try
            {
                await _receiveLoop.ConfigureAwait(false);
            }
            catch
            {
                // ignored on shutdown
            }
        }

        _udp.Dispose();
        _cts.Dispose();
    }
}
