namespace ShortP2P.Discovery;

/// <summary>Display and picker helpers for <see cref="VoiceNoiseSuppressionLevel" />.</summary>
public static class VoiceNoiseSuppressionLevelExtensions
{
    /// <summary>Picker order: Off, Low, Moderate, High, VeryHigh.</summary>
    public static readonly VoiceNoiseSuppressionLevel[] AllLevels =
    [
        VoiceNoiseSuppressionLevel.Off,
        VoiceNoiseSuppressionLevel.Low,
        VoiceNoiseSuppressionLevel.Moderate,
        VoiceNoiseSuppressionLevel.High,
        VoiceNoiseSuppressionLevel.VeryHigh
    ];

    public static string GetDisplayLabel(this VoiceNoiseSuppressionLevel level)
    {
        return level switch
        {
            VoiceNoiseSuppressionLevel.Off => "Off",
            VoiceNoiseSuppressionLevel.Low => "Low",
            VoiceNoiseSuppressionLevel.Moderate => "Moderate",
            VoiceNoiseSuppressionLevel.High => "High",
            VoiceNoiseSuppressionLevel.VeryHigh => "VeryHigh",
            _ => level.ToString()
        };
    }
}
