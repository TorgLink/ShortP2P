namespace ShortP2P.Client.Groups.Models;

/// <summary>Attachment category for <see cref="AttachmentPolicy"/> limits (TRL-97).</summary>
public enum GroupAttachmentKind : byte
{
    Photo = 0,
    Video = 1,
    Voice = 2,
    OtherBinary = 3
}
