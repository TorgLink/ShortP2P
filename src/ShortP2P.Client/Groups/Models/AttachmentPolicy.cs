namespace ShortP2P.Client.Groups.Models;

/// <summary>Owner-controlled attachment toggles and max sizes for a group (§2 #17 / §6.3a).</summary>
public sealed class AttachmentPolicy
{
    /// <summary>Default photo cap: 100 KiB.</summary>
    public const int DefaultMaxPhotoBytes = 100 * 1024;

    /// <summary>Default video cap: 1 MiB.</summary>
    public const int DefaultMaxVideoBytes = 1 * 1024 * 1024;

    /// <summary>Default documents/other binary cap: 5 MiB.</summary>
    public const int DefaultMaxOtherBinaryBytes = 5 * 1024 * 1024;

    /// <summary>
    /// Default voice cap: 90 KiB (92 160 B) — 1 min Economy OGG Opus @ ~12 kbit/s,
    /// Concentus measurement rounded up to 10 KiB.
    /// </summary>
    public const int DefaultMaxVoiceBytes = 90 * 1024;

    public bool AllowPhoto { get; set; } = true;
    public bool AllowVideo { get; set; } = true;
    public bool AllowVoice { get; set; } = true;
    public bool AllowOtherBinary { get; set; } = true;

    public int MaxPhotoBytes { get; set; } = DefaultMaxPhotoBytes;
    public int MaxVideoBytes { get; set; } = DefaultMaxVideoBytes;
    public int MaxVoiceBytes { get; set; } = DefaultMaxVoiceBytes;
    public int MaxOtherBinaryBytes { get; set; } = DefaultMaxOtherBinaryBytes;

    public static AttachmentPolicy CreateDefault() => new();

    public AttachmentPolicy Clone() => new()
    {
        AllowPhoto = AllowPhoto,
        AllowVideo = AllowVideo,
        AllowVoice = AllowVoice,
        AllowOtherBinary = AllowOtherBinary,
        MaxPhotoBytes = MaxPhotoBytes,
        MaxVideoBytes = MaxVideoBytes,
        MaxVoiceBytes = MaxVoiceBytes,
        MaxOtherBinaryBytes = MaxOtherBinaryBytes
    };
}
