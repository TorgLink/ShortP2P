namespace ShortP2P.Client.Groups.Models;

/// <summary>
/// Result of planning compress-to-fit against group <see cref="AttachmentPolicy"/> (TRL-97).
/// UI may offer a dialog; <see cref="SuggestedJpegQuality"/> is chosen automatically.
/// </summary>
public sealed class GroupAttachmentCompressPlan
{
    public required GroupAttachmentKind Kind { get; init; }

    /// <summary>Whether the policy allows this attachment type at all.</summary>
    public bool TypeAllowed { get; init; }

    /// <summary>Policy max size for <see cref="Kind"/>.</summary>
    public int MaxBytes { get; init; }

    public int SourceBytes { get; init; }

    /// <summary>True when type is allowed and source exceeds <see cref="MaxBytes"/>.</summary>
    public bool NeedsCompression { get; init; }

    /// <summary>
    /// Auto-chosen JPEG quality hint for image compress-to-fit (28–90).
    /// Non-image kinds may ignore this until dedicated compressors exist.
    /// </summary>
    public int SuggestedJpegQuality { get; init; }
}
