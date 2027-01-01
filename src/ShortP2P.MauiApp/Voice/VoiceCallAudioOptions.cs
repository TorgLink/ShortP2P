namespace ShortP2P.MauiApp.Voice;

/// <summary>Initial audio settings for one voice-call media session.</summary>
public sealed record VoiceCallAudioOptions
{
    /// <summary>Opus target bitrate per direction, 6–12 kbit/s.</summary>
    public int BitrateKbps { get; init; } = 8;

    /// <summary>Opus frame duration. Prototype server path uses 60 ms.</summary>
    public int FrameMs { get; init; } = 60;

    /// <summary>On-device noise suppression level.</summary>
    public VoiceNoiseSuppressionLevel NoiseSuppressionLevel { get; init; } = VoiceNoiseSuppressionLevel.High;

    /// <summary>On-device acoustic echo cancellation. Must remain on for speakerphone use.</summary>
    public bool EchoCancellationEnabled { get; init; } = true;
}
