namespace ShortP2P.MauiApp.Voice;

/// <summary>
///     Maps between the persisted settings enum (<see cref="ShortP2P.Discovery.VoiceNoiseSuppressionLevel" />,
///     compiled into ShortP2P.Discovery) and the call-audio-engine enum
///     (<see cref="VoiceNoiseSuppressionLevel" />) used by <see cref="VoiceCallAudioOptions" />.
///     The two enums have identical numeric values.
/// </summary>
public static class VoiceNoiseSuppressionLevelMapping
{
    /// <summary>Converts a persisted routing setting to the audio-engine noise-suppression level.</summary>
    public static ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel ToAudioEngineLevel(
        this ShortP2P.Discovery.VoiceNoiseSuppressionLevel level)
    {
        return level switch
        {
            ShortP2P.Discovery.VoiceNoiseSuppressionLevel.Off => ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel.Off,
            ShortP2P.Discovery.VoiceNoiseSuppressionLevel.Low => ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel.Low,
            ShortP2P.Discovery.VoiceNoiseSuppressionLevel.Moderate =>
                ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel.Moderate,
            ShortP2P.Discovery.VoiceNoiseSuppressionLevel.High => ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel.High,
            ShortP2P.Discovery.VoiceNoiseSuppressionLevel.VeryHigh =>
                ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel.VeryHigh,
            _ => ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel.High
        };
    }

    /// <summary>Converts an audio-engine noise-suppression level back to the persisted routing setting.</summary>
    public static ShortP2P.Discovery.VoiceNoiseSuppressionLevel ToSettingsLevel(
        this ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel level)
    {
        return level switch
        {
            ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel.Off => ShortP2P.Discovery.VoiceNoiseSuppressionLevel.Off,
            ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel.Low => ShortP2P.Discovery.VoiceNoiseSuppressionLevel.Low,
            ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel.Moderate =>
                ShortP2P.Discovery.VoiceNoiseSuppressionLevel.Moderate,
            ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel.High => ShortP2P.Discovery.VoiceNoiseSuppressionLevel.High,
            ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel.VeryHigh =>
                ShortP2P.Discovery.VoiceNoiseSuppressionLevel.VeryHigh,
            _ => ShortP2P.Discovery.VoiceNoiseSuppressionLevel.High
        };
    }
}
