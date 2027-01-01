#if WINDOWS
using System.Threading.Channels;
using Concentus;
using Concentus.Enums;
using SoundFlow.Abstracts;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Components;
using SoundFlow.Enums;
using SoundFlow.Extensions.WebRtc.Apm;
using SoundFlow.Extensions.WebRtc.Apm.Modifiers;
using SoundFlow.Providers;
using SoundFlow.Structs;
using SFAudioFormat = SoundFlow.Structs.AudioFormat;

namespace ShortP2P.MauiApp.Voice;

/// <summary>
///     Windows on-device audio engine for the experimental one-to-one voice-call slice.
///     <para>
///         Capture and playback run through SoundFlow (MiniAudio backend); the on-device WebRTC Audio Processing
///         Module performs acoustic echo cancellation (AEC) and noise suppression (NS); Concentus encodes and
///         decodes Opus 48 kHz mono frames. The server only relays encoded Opus payloads and never processes audio.
///     </para>
///     <para>
///         AEC is wired by giving the APM a <see cref="FullDuplexDevice" /> whose playback half feeds the AEC
///         reverse stream; NS level is applied from <see cref="VoiceCallAudioOptions" /> and can be changed at
///         runtime through <see cref="SetNoiseSuppression" />.
///     </para>
/// </summary>
public sealed class WindowsVoiceCallAudioEngine : IVoiceCallAudioEngine
{
    /// <summary>Opus / APM sample rate used by the prototype (Hz).</summary>
    public const int SampleRateHz = 48_000;

    /// <summary>Number of audio channels used by the prototype (mono).</summary>
    public const int ChannelCount = 1;

    private const int MinBitrateKbps = 6;
    private const int MaxBitrateKbps = 12;
    private const int MaxFrameSamples = SampleRateHz * 60 / 1000; // 2880 = 60 ms
    private const int EncodeBufferBytes = 4096;

    // 500 ms of 48 kHz mono float samples: absorbs relay jitter, then drops newest incoming frames.
    private const int PlaybackQueueMaxSamples = SampleRateHz / 2;
    private const int CaptureFrameQueueDepth = 8;
    private const int PlaybackFrameQueueDepth = 32;
    private const int RuntimeErrorThrottleMs = 2000;

    // SoundFlow's MiniAudio engine owns a native context; one shared instance per process mirrors the
    // upstream SIPSorceryMedia.SoundFlow integration. Devices are created and disposed per call.
    private static readonly Lazy<MiniAudioEngine> SharedEngine =
        new(() => new MiniAudioEngine(), LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private readonly object _captureLock = new();
    private readonly object _encoderLock = new();

    // Guarded by _encoderLock.
    private readonly byte[] _encodeBuffer = new byte[EncodeBufferBytes];
    private IOpusEncoder? _encoder;
    private IOpusDecoder? _decoder;

    // Only touched by the playback worker (allocated once, reused per frame).
    private readonly short[] _decodeShort = new short[MaxFrameSamples];
    private readonly float[] _decodeFloat = new float[MaxFrameSamples];

    // Only touched from the capture callback while _captureLock is held (and re-allocated on Start).
    private float[] _captureAccum = new float[MaxFrameSamples];
    private int _captureAccumCount;
    private int _frameSamples = MaxFrameSamples;
    private int _requestedBitrateKbps = 8;

    private bool _disposed;
    private volatile bool _running;
    private volatile bool _muted;
    private int _aecLatencyMs = 40;
    private long _lastRuntimeErrorTicks;

    private MiniAudioEngine? _engine;
    private FullDuplexDevice? _device;
    private Recorder? _recorder;
    private WebRtcApmModifier? _apm;
    private SoundPlayer? _player;
    private QueueDataProvider? _playbackProvider;
    private Channel<short[]>? _captureFrames;
    private Channel<byte[]>? _playbackFrames;
    private CancellationTokenSource? _workerCts;
    private Task? _captureWorkerTask;
    private Task? _playbackWorkerTask;

    private long _droppedCaptureFrames;
    private long _droppedIncomingFrames;
    private long _decodeErrors;

    /// <summary>Raised on the capture worker with one encoded Opus frame (raw payload, no transport header).</summary>
    public event Action<byte[]>? EncodedFrameReady;

    /// <summary>Raised with a user-readable audio-device or codec error.</summary>
    public event Action<string>? AudioError;

    /// <summary>True on Windows; audio devices are checked in <see cref="StartAsync" />.</summary>
    public bool IsSupported => true;

    /// <summary>
    ///     Estimated output latency in milliseconds handed to WebRTC AEC (0–500, default 40).
    ///     Read when <see cref="StartAsync" /> runs.
    /// </summary>
    public int AecLatencyMs
    {
        get => Volatile.Read(ref _aecLatencyMs);
        set => Volatile.Write(ref _aecLatencyMs, Math.Clamp(value, 0, 500));
    }

    /// <summary>
    ///     Use WebRTC AEC mobile mode (tolerates more latency, slightly less aggressive).
    ///     Read when <see cref="StartAsync" /> runs.
    /// </summary>
    public bool AecMobileMode { get; set; }

    /// <summary>Number of captured PCM frames dropped because the encoder worker was behind. Diagnostics only.</summary>
    public long DroppedCaptureFrames => Interlocked.Read(ref _droppedCaptureFrames);

    /// <summary>Number of incoming Opus frames dropped because the playback queue was full. Diagnostics only.</summary>
    public long DroppedIncomingFrames => Interlocked.Read(ref _droppedIncomingFrames);

    /// <summary>Number of incoming Opus frames that failed to decode. Diagnostics only.</summary>
    public long DecodeErrors => Interlocked.Read(ref _decodeErrors);

    /// <inheritdoc />
    public async Task StartAsync(VoiceCallAudioOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(WindowsVoiceCallAudioEngine));
            if (_running)
                throw new InvalidOperationException("Voice-call audio engine is already running.");

            try
            {
                ValidateOptions(options);
                cancellationToken.ThrowIfCancellationRequested();
                _running = true;
                InitializeAndStart(options);
            }
            catch (OperationCanceledException)
            {
                _running = false;
                await StopCoreAsync().ConfigureAwait(false);
                throw;
            }
            catch (Exception ex)
            {
                _running = false;
                await StopCoreAsync().ConfigureAwait(false);

                var message = ex is StartFailureException
                    ? ex.Message
                    : $"Voice-call audio failed to start: {ex.Message}";
                RaiseAudioError(message);

                if (ex is ArgumentException or NotSupportedException)
                    throw;
                throw new InvalidOperationException(message, ex);
            }
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    /// <inheritdoc />
    public async Task StopAsync()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
                return;
            await StopCoreAsync().ConfigureAwait(false);
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    /// <inheritdoc />
    public void EnqueueEncodedFrame(byte[] opusFrame)
    {
        if (opusFrame is null || opusFrame.Length == 0 || !_running)
            return;

        var channel = _playbackFrames;
        if (channel is null)
            return;

        // Copy: the network loop owns (and may reuse) its receive buffer.
        var copy = new byte[opusFrame.Length];
        Buffer.BlockCopy(opusFrame, 0, copy, 0, copy.Length);

        // Never block the network loop: bounded channel, oldest frame is dropped when the worker is behind.
        if (!channel.Writer.TryWrite(copy))
            Interlocked.Increment(ref _droppedIncomingFrames);
    }

    /// <inheritdoc />
    public void SetBitrateKbps(int bitrateKbps)
    {
        var clamped = Math.Clamp(bitrateKbps, MinBitrateKbps, MaxBitrateKbps);
        lock (_encoderLock)
        {
            _requestedBitrateKbps = clamped;
            if (!_running || _encoder is null)
                return;

            try
            {
                _encoder.Bitrate = clamped * 1000;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                RaiseRuntimeError($"Could not change the Opus bitrate: {ex.Message}");
            }
        }
    }

    /// <inheritdoc />
    public void SetNoiseSuppression(VoiceNoiseSuppressionLevel level)
    {
        if (!Enum.IsDefined(typeof(VoiceNoiseSuppressionLevel), level))
            throw new ArgumentOutOfRangeException(nameof(level), level, "Unknown noise-suppression level.");

        var apm = _apm;
        if (apm is null)
            return;

        try
        {
            if (level == VoiceNoiseSuppressionLevel.Off)
            {
                // WebRTC APM has no "Off" level: disable the NS stage instead.
                apm.NoiseSuppression.Enabled = false;
                return;
            }

            // Level first, then enable, so the stage never runs with a stale level.
            apm.NoiseSuppression.Level = ToApmLevel(level);
            apm.NoiseSuppression.Enabled = true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RaiseRuntimeError($"Could not apply noise suppression '{level}': {ex.Message}");
        }
    }

    /// <inheritdoc />
    public void SetMuted(bool muted)
    {
        // Capture and AEC keep running while muted so the echo canceller stays adapted and the relay
        // keeps receiving regularly spaced frames; the capture worker encodes silence in place of the mic.
        _muted = muted;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
                return;

            await StopCoreAsync().ConfigureAwait(false);
            _disposed = true;
            EncodedFrameReady = null;
            AudioError = null;
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    // ---------------------------------------------------------------------
    // Start / stop internals
    // ---------------------------------------------------------------------

    private void ValidateOptions(VoiceCallAudioOptions options)
    {
        if (options.FrameMs is not (40 or 60))
            throw new ArgumentOutOfRangeException(nameof(options),
                $"FrameMs must be 40 or 60 ms for the voice-call prototype; got {options.FrameMs}.");

        if (!Enum.IsDefined(typeof(VoiceNoiseSuppressionLevel), options.NoiseSuppressionLevel))
            throw new ArgumentOutOfRangeException(nameof(options),
                $"Unknown noise-suppression level: {options.NoiseSuppressionLevel}.");

        _frameSamples = SampleRateHz * options.FrameMs / 1000;
        _requestedBitrateKbps = Math.Clamp(options.BitrateKbps, MinBitrateKbps, MaxBitrateKbps);
        _captureAccum = new float[_frameSamples];
        _captureAccumCount = 0;
        _muted = false;
        _lastRuntimeErrorTicks = 0;
    }

    private void InitializeAndStart(VoiceCallAudioOptions options)
    {
        var engine = SharedEngine.Value;
        _engine = engine;
        engine.UpdateAudioDevicesInfo();
        if (engine.CaptureDevices.Length == 0)
            throw new StartFailureException(
                "Voice-call audio failed to start: no microphone (capture device) is available.");
        if (engine.PlaybackDevices.Length == 0)
            throw new StartFailureException(
                "Voice-call audio failed to start: no speaker (playback device) is available.");

        var format = new SFAudioFormat
        {
            Format = SampleFormat.F32,
            Channels = ChannelCount,
            Layout = ChannelLayout.Mono,
            SampleRate = SampleRateHz
        };

        // A full-duplex device is required: SoundFlow's WebRTC APM subscribes its AEC reverse stream to the
        // playback half of a FullDuplexDevice. A standalone playback device is not wired to the APM in
        // SoundFlow 1.4.2 (it only handles AudioCaptureDevice/FullDuplexDevice), which would leave AEC
        // without a far-end reference; with a full-duplex device the actual rendered speaker mix is used.
        var device = engine.InitializeFullDuplexDevice(null, null, format);
        _device = device;

        var apm = new WebRtcApmModifier(
            device,
            aecEnabled: options.EchoCancellationEnabled,
            aecMobileMode: AecMobileMode,
            aecLatencyMs: Volatile.Read(ref _aecLatencyMs),
            nsEnabled: options.NoiseSuppressionLevel != VoiceNoiseSuppressionLevel.Off,
            nsLevel: ToApmLevel(options.NoiseSuppressionLevel),
            agc1Enabled: false,
            agcMode: GainControlMode.AdaptiveDigital,
            agcTargetLevel: -3,
            agcCompressionGain: 9,
            agcLimiter: true,
            agc2Enabled: false,
            hpfEnabled: true,
            preAmpEnabled: false,
            preAmpGain: 1.0f,
            useMultichannelCapture: false,
            useMultichannelRender: false,
            downmixMethod: DownmixMethod.AverageChannels);
        _apm = apm;

        // Capture callback receives the APM-processed near-end audio (48 kHz mono F32).
        var recorder = new Recorder(device.CaptureDevice, OnCaptureProcessed);
        recorder.AddModifier(apm);
        _recorder = recorder;

        // Incoming Opus frames are decoded on the playback worker and queued as 48 kHz mono F32 samples.
        var provider = new QueueDataProvider(format, PlaybackQueueMaxSamples, QueueFullBehavior.Drop);
        _playbackProvider = provider;
        var player = new SoundPlayer(engine, format, provider);
        _player = player;
        device.MasterMixer.AddComponent(player);

        lock (_encoderLock)
        {
            // OpusCodecFactory picks the native Opus library when one is available and falls back to the
            // managed Concentus implementation otherwise.
            _encoder = OpusCodecFactory.CreateEncoder(SampleRateHz, ChannelCount,
                OpusApplication.OPUS_APPLICATION_VOIP);
            _encoder.Bitrate = _requestedBitrateKbps * 1000;
            _encoder.Complexity = 5;
            _encoder.UseVBR = true;
            _encoder.UseDTX = false;
            _encoder.UseInbandFEC = false;
            _encoder.SignalType = OpusSignal.OPUS_SIGNAL_VOICE;
            _decoder = OpusCodecFactory.CreateDecoder(SampleRateHz, ChannelCount);
        }

        var cts = new CancellationTokenSource();
        var captureFrames = Channel.CreateBounded<short[]>(new BoundedChannelOptions(CaptureFrameQueueDepth)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = true
        });
        var playbackFrames = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(PlaybackFrameQueueDepth)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });
        _workerCts = cts;
        _captureFrames = captureFrames;
        _playbackFrames = playbackFrames;
        _captureWorkerTask = Task.Run(() => CaptureWorkerLoopAsync(captureFrames.Reader, cts.Token));
        _playbackWorkerTask = Task.Run(() => PlaybackWorkerLoopAsync(playbackFrames.Reader, cts.Token));

        var startResult = recorder.StartRecording();
        if (startResult.IsFailure)
            throw new StartFailureException(
                "Voice-call audio failed to start: could not start the microphone recorder " +
                $"({startResult.Error?.Message ?? "unknown error"}).");

        try
        {
            device.Start();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new StartFailureException(
                $"Voice-call audio failed to start: could not open microphone/speaker devices ({ex.Message}).", ex);
        }

        player.Play();
    }

    /// <summary>Stops capture/playback, drains workers and releases every device/codec owned by one call.</summary>
    private async Task StopCoreAsync()
    {
        _running = false;

        var device = _device;
        var recorder = _recorder;
        var apm = _apm;
        var player = _player;
        var provider = _playbackProvider;
        var captureFrames = _captureFrames;
        var playbackFrames = _playbackFrames;
        var workerCts = _workerCts;
        var captureWorker = _captureWorkerTask;
        var playbackWorker = _playbackWorkerTask;

        if (device is not null)
        {
            try
            {
                device.Stop();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                RaiseRuntimeError($"Stopping audio devices failed: {ex.Message}");
            }

            // Start() may have failed after only one half came up; stop both halves explicitly.
            try
            {
                device.CaptureDevice.Stop();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                RaiseRuntimeError($"Stopping the microphone failed: {ex.Message}");
            }

            try
            {
                device.PlaybackDevice.Stop();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                RaiseRuntimeError($"Stopping the speaker failed: {ex.Message}");
            }
        }

        if (recorder is not null)
        {
            if (apm is not null)
            {
                try
                {
                    recorder.RemoveModifier(apm);
                }
                catch
                {
                    // best effort during teardown
                }
            }

            try
            {
                if (recorder.State != PlaybackState.Stopped)
                    await recorder.StopRecordingAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                RaiseRuntimeError($"Stopping the microphone recorder failed: {ex.Message}");
            }
        }

        if (apm is not null)
        {
            try
            {
                apm.Dispose();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                RaiseRuntimeError($"Releasing echo cancellation/noise suppression failed: {ex.Message}");
            }
        }

        // Stop the workers after devices/recorder are stopped, before disposing codecs/playback queue.
        captureFrames?.Writer.TryComplete();
        playbackFrames?.Writer.TryComplete();
        if (workerCts is not null)
        {
            try
            {
                workerCts.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        if (captureWorker is not null)
        {
            try
            {
                await captureWorker.ConfigureAwait(false);
            }
            catch
            {
                // worker already reported its own error
            }
        }

        if (playbackWorker is not null)
        {
            try
            {
                await playbackWorker.ConfigureAwait(false);
            }
            catch
            {
                // worker already reported its own error
            }
        }

        if (player is not null)
        {
            try
            {
                player.Stop();
            }
            catch
            {
                // best effort during teardown
            }

            if (device is not null)
            {
                try
                {
                    device.MasterMixer.RemoveComponent(player);
                }
                catch
                {
                    // best effort during teardown
                }
            }

            try
            {
                player.Dispose();
            }
            catch
            {
                // best effort during teardown
            }
        }

        if (recorder is not null)
        {
            try
            {
                recorder.Dispose();
            }
            catch
            {
                // best effort during teardown
            }
        }

        if (provider is not null)
        {
            try
            {
                provider.Dispose();
            }
            catch
            {
                // best effort during teardown
            }
        }

        if (device is not null)
        {
            try
            {
                device.Dispose();
            }
            catch
            {
                // best effort during teardown
            }
        }

        workerCts?.Dispose();

        lock (_encoderLock)
        {
            _encoder = null;
            _decoder = null;
        }

        _workerCts = null;
        _captureWorkerTask = null;
        _playbackWorkerTask = null;
        _captureFrames = null;
        _playbackFrames = null;
        _device = null;
        _recorder = null;
        _apm = null;
        _player = null;
        _playbackProvider = null;
        _engine = null;
        lock (_captureLock)
        {
            // Drain any in-flight capture callback before a later Start reuses the accumulator.
            _captureAccumCount = 0;
        }
    }

    // ---------------------------------------------------------------------
    // Capture: APM-processed F32 -> 40/60 ms S16 frames -> channel
    // ---------------------------------------------------------------------

    private void OnCaptureProcessed(Span<float> samples, Capability capability)
    {
        if (!_running || capability != Capability.Record || samples.IsEmpty)
            return;

        lock (_captureLock)
        {
            if (!_running)
                return;

            var channel = _captureFrames;
            if (channel is null)
                return;

            var frameSamples = _frameSamples;
            var accum = _captureAccum;
            var count = _captureAccumCount;
            var offset = 0;

            while (offset < samples.Length)
            {
                var take = Math.Min(frameSamples - count, samples.Length - offset);
                samples.Slice(offset, take).CopyTo(accum.AsSpan(count, take));
                count += take;
                offset += take;

                if (count < frameSamples)
                    continue;

                var pcm = new short[frameSamples];
                for (var i = 0; i < frameSamples; i++)
                {
                    var v = accum[i];
                    if (!float.IsFinite(v))
                        v = 0f;
                    pcm[i] = (short)Math.Clamp(v * 32767f, -32768f, 32767f);
                }

                if (!channel.Writer.TryWrite(pcm))
                    Interlocked.Increment(ref _droppedCaptureFrames);
                count = 0;
            }

            _captureAccumCount = count;
        }
    }

    private async Task CaptureWorkerLoopAsync(ChannelReader<short[]> reader, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var pcm in reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                if (!_running)
                    break;

                byte[] payload;
                lock (_encoderLock)
                {
                    var encoder = _encoder;
                    if (encoder is null)
                        break;

                    try
                    {
                        // Muted: keep AEC running on the real mic, but send silence so the peer hears nothing.
                        if (_muted)
                            Array.Clear(pcm);

                        var written = encoder.Encode(pcm.AsSpan(), pcm.Length, _encodeBuffer.AsSpan(),
                            _encodeBuffer.Length);
                        if (written <= 0)
                        {
                            RaiseRuntimeError($"Opus encoder returned no data ({written}).");
                            continue;
                        }

                        payload = new byte[written];
                        Buffer.BlockCopy(_encodeBuffer, 0, payload, 0, written);
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException)
                    {
                        RaiseRuntimeError($"Opus encoding failed: {ex.Message}");
                        continue;
                    }
                }

                InvokeEncodedFrameReady(payload);
            }
        }
        catch (OperationCanceledException)
        {
            // normal shutdown
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RaiseRuntimeError($"Voice capture worker stopped unexpectedly: {ex.Message}");
        }
    }

    private void InvokeEncodedFrameReady(byte[] payload)
    {
        var handler = EncodedFrameReady;
        if (handler is null)
            return;

        try
        {
            handler(payload);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RaiseRuntimeError($"EncodedFrameReady handler failed: {ex.Message}");
        }
    }

    // ---------------------------------------------------------------------
    // Playback: incoming Opus -> decode -> SoundFlow playback queue
    // ---------------------------------------------------------------------

    private async Task PlaybackWorkerLoopAsync(ChannelReader<byte[]> reader, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var frame in reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                if (!_running)
                    break;

                const int maxFrameSamples = MaxFrameSamples;
                var decoder = _decoder;
                var provider = _playbackProvider;
                if (decoder is null || provider is null)
                    break;

                int decoded;
                try
                {
                    // The sample count returned by Concentus is whatever the packet carries (40 or 60 ms).
                    decoded = decoder.Decode(frame.AsSpan(), _decodeShort.AsSpan(), maxFrameSamples, false);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    Interlocked.Increment(ref _decodeErrors);
                    RaiseRuntimeError($"Could not decode an incoming Opus frame: {ex.Message}");
                    continue;
                }

                if (decoded <= 0)
                    continue;

                for (var i = 0; i < decoded; i++)
                    _decodeFloat[i] = _decodeShort[i] / 32768f;

                try
                {
                    provider.AddSamples(_decodeFloat.AsSpan(0, decoded));
                }
                catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException)
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // normal shutdown
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RaiseRuntimeError($"Voice playback worker stopped unexpectedly: {ex.Message}");
        }
    }

    // ---------------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------------

    private static NoiseSuppressionLevel ToApmLevel(VoiceNoiseSuppressionLevel level)
    {
        return level switch
        {
            VoiceNoiseSuppressionLevel.Low => NoiseSuppressionLevel.Low,
            VoiceNoiseSuppressionLevel.Moderate => NoiseSuppressionLevel.Moderate,
            VoiceNoiseSuppressionLevel.High => NoiseSuppressionLevel.High,
            VoiceNoiseSuppressionLevel.VeryHigh => NoiseSuppressionLevel.VeryHigh,
            // "Off" is implemented by disabling the NS stage; the level value itself is irrelevant then.
            _ => NoiseSuppressionLevel.Low
        };
    }

    private void RaiseRuntimeError(string message)
    {
        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _lastRuntimeErrorTicks);
        if (now - last < RuntimeErrorThrottleMs)
            return;
        if (Interlocked.CompareExchange(ref _lastRuntimeErrorTicks, now, last) != last)
            return;
        RaiseAudioError(message);
    }

    private void RaiseAudioError(string message)
    {
        var handler = AudioError;
        if (handler is null)
            return;

        try
        {
            handler(message);
        }
        catch
        {
            // The UI error handler must never take down the audio worker.
        }
    }

    private sealed class StartFailureException(string message, Exception? innerException = null)
        : Exception(message, innerException);
}
#else
namespace ShortP2P.MauiApp.Voice;

/// <summary>
///     Non-Windows build of the prototype audio engine: it exists so call sites compile unchanged, but it
///     reports <see cref="UnsupportedVoiceCallAudioEngine.IsSupported" /> = false and fails StartAsync honestly.
///     Android audio capture/playback is not implemented in this prototype.
/// </summary>
public sealed class WindowsVoiceCallAudioEngine : UnsupportedVoiceCallAudioEngine
{
}
#endif
