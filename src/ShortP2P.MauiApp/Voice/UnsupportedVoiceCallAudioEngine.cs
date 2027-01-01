namespace ShortP2P.MauiApp.Voice;

/// <summary>
///     Honest stub for platforms where the experimental voice-call audio path is not implemented
///     (everything except Windows in this prototype). It reports <see cref="IsSupported" /> = false and
///     raises <see cref="AudioError" /> / throws from <see cref="StartAsync" /> instead of pretending
///     to capture or play audio.
/// </summary>
public class UnsupportedVoiceCallAudioEngine : IVoiceCallAudioEngine
{
    /// <summary>User-readable reason reported on unsupported platforms.</summary>
    public const string NotSupportedMessage =
        "Voice-call audio is only implemented for Windows in this prototype.";

    private bool _disposed;

#pragma warning disable CS0067 // Never raised: no audio path exists on this platform.
    public event Action<byte[]>? EncodedFrameReady;
    public event Action<string>? AudioError;
#pragma warning restore CS0067

    public bool IsSupported => false;

    public Task StartAsync(VoiceCallAudioOptions options, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        AudioError?.Invoke(NotSupportedMessage);
        throw new NotSupportedException(NotSupportedMessage);
    }

    public Task StopAsync() => Task.CompletedTask;

    public void EnqueueEncodedFrame(byte[] opusFrame)
    {
        // No playback path exists on this platform; incoming frames are intentionally dropped.
    }

    public void SetBitrateKbps(int bitrateKbps)
    {
    }

    public void SetNoiseSuppression(VoiceNoiseSuppressionLevel level)
    {
    }

    public void SetMuted(bool muted)
    {
    }

    public ValueTask DisposeAsync()
    {
        _disposed = true;
        return ValueTask.CompletedTask;
    }
}
