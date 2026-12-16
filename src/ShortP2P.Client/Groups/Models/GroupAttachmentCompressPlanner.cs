namespace ShortP2P.Client.Groups.Models;

/// <summary>
/// TRL-97: read group <see cref="AttachmentPolicy"/> and plan compress-to-fit with auto quality.
/// Shared by clients; does not perform compression itself.
/// </summary>
public static class GroupAttachmentCompressPlanner
{
    public const int MinJpegQuality = 28;
    public const int MaxJpegQuality = 90;

    public static GroupAttachmentKind ClassifyMime(string? mime)
    {
        var m = mime ?? "";
        if (m.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return GroupAttachmentKind.Photo;
        if (m.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            return GroupAttachmentKind.Video;
        if (m.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
            return GroupAttachmentKind.Voice;
        return GroupAttachmentKind.OtherBinary;
    }

    public static bool TryGetLimit(AttachmentPolicy policy, GroupAttachmentKind kind, out int maxBytes, out bool allowed)
    {
        ArgumentNullException.ThrowIfNull(policy);
        switch (kind)
        {
            case GroupAttachmentKind.Photo:
                maxBytes = policy.MaxPhotoBytes;
                allowed = policy.AllowPhoto;
                return true;
            case GroupAttachmentKind.Video:
                maxBytes = policy.MaxVideoBytes;
                allowed = policy.AllowVideo;
                return true;
            case GroupAttachmentKind.Voice:
                maxBytes = policy.MaxVoiceBytes;
                allowed = policy.AllowVoice;
                return true;
            case GroupAttachmentKind.OtherBinary:
                maxBytes = policy.MaxOtherBinaryBytes;
                allowed = policy.AllowOtherBinary;
                return true;
            default:
                maxBytes = 0;
                allowed = false;
                return false;
        }
    }

    /// <summary>Plan against a group's current AttachmentPolicy (from Actual State / snapshot).</summary>
    public static GroupAttachmentCompressPlan Plan(AttachmentPolicy policy, string? mime, int sourceBytes)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (sourceBytes < 0)
            throw new ArgumentOutOfRangeException(nameof(sourceBytes));

        var kind = ClassifyMime(mime);
        TryGetLimit(policy, kind, out var maxBytes, out var allowed);
        var needs = allowed && sourceBytes > maxBytes;
        return new GroupAttachmentCompressPlan
        {
            Kind = kind,
            TypeAllowed = allowed,
            MaxBytes = maxBytes,
            SourceBytes = sourceBytes,
            NeedsCompression = needs,
            SuggestedJpegQuality = SuggestJpegQuality(sourceBytes, maxBytes)
        };
    }

    /// <summary>
    /// Heuristic JPEG quality for compress-to-fit: tighter remaining budget → lower quality.
    /// Clients may pass this into ImageSharp / existing compressors.
    /// </summary>
    public static int SuggestJpegQuality(int sourceBytes, int maxBytes)
    {
        if (maxBytes <= 0)
            return MinJpegQuality;
        if (sourceBytes <= maxBytes)
            return MaxJpegQuality;

        var ratio = (double)maxBytes / Math.Max(1, sourceBytes);
        var q = (int)Math.Round(MinJpegQuality + (MaxJpegQuality - MinJpegQuality) * Math.Clamp(ratio, 0.05, 1.0));
        return Math.Clamp(q, MinJpegQuality, MaxJpegQuality);
    }
}
