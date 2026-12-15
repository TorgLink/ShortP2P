namespace ShortP2P.Client.Groups.Models;

/// <summary>Owner-controlled attachment toggles and max sizes for a group.</summary>
public sealed class AttachmentPolicy
{
    public const int DefaultMaxPhotoBytes = 100 * 1024;
    public const int DefaultMaxVideoBytes = 1 * 1024 * 1024;
    public const int DefaultMaxOtherBinaryBytes = 5 * 1024 * 1024;
    /// <summary>90 KiB — 1 min Economy OGG Opus measurement rounded up to 10 KiB.</summary>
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
