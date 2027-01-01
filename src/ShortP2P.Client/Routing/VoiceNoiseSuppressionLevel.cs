namespace ShortP2P.Discovery;

/// <summary>
///     On-device noise-suppression aggressiveness for experimental voice calls.
///     This is the settings/shared equivalent of <c>ShortP2P.MauiApp.Voice.VoiceNoiseSuppressionLevel</c>:
///     routing settings are compiled into ShortP2P.Discovery and the Fx48 client, which cannot reference the MAUI app.
/// </summary>
public enum VoiceNoiseSuppressionLevel
{
    Off = 0,
    Low = 1,
    Moderate = 2,
    High = 3,
    VeryHigh = 4
}
