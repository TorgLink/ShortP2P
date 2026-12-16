using ShortP2P.Client.Groups.Wire;

namespace ShortP2P.Client.Groups.Models;

/// <summary>Payload carried by a Change Request (one ChangeType at a time).</summary>
public sealed class GroupChangeData
{
    public string? TargetNetworkId { get; set; }
    public string? TargetFingerprint { get; set; }
    public string? TargetPublicKeyMaterial { get; set; }
    public bool TargetIsBot { get; set; }
    public string? TargetNickName { get; set; }
    public string? Name { get; set; }
    public string? AvatarId { get; set; }
    public AttachmentPolicy? AttachmentPolicy { get; set; }
    public BanReasonCode BanReason { get; set; } = BanReasonCode.Unspecified;
    /// <summary>Optional free text ≤ <see cref="BanReasonLimits.CommentMaxLength"/> chars alongside BanReason 1–15.</summary>
    public string? BanReasonComment { get; set; }
    public Guid? JoinRequestId { get; set; }
}
