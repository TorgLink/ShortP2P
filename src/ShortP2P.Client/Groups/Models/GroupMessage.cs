using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Models;

/// <summary>MSG contour frame for the local group feed.</summary>
public sealed class GroupMessage
{
    public required Guid MessageId { get; init; }
    public required Guid GroupId { get; init; }
    public required string AuthorNetworkId { get; init; }
    public string AuthorFingerprint { get; set; } = "";
    public required GroupMsgKind Kind { get; init; }
    public required DateTime TimestampUtc { get; init; }
    public string Text { get; set; } = "";
    public string MimeType { get; set; } = "";
    public int AttachmentSizeBytes { get; set; }
    public bool HardDeleted { get; set; }
}
