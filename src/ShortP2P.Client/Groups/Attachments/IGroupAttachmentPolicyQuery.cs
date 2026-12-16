using ShortP2P.Client.Groups.Models;

namespace ShortP2P.Client.Groups.Attachments;

/// <summary>
/// Reads the group's current attachment policy (toggles + max sizes) from Actual State.
/// Source of truth: owner <c>SetAttachmentPolicy</c> / <see cref="AttachmentPolicy"/>.
/// </summary>
public interface IGroupAttachmentPolicyQuery
{
    /// <summary>
    /// Returns the policy for <paramref name="groupId"/>, or <c>null</c> if the group is unknown locally.
    /// </summary>
    Task<AttachmentPolicy?> GetAttachmentPolicyAsync(
        int userId,
        Guid groupId,
        CancellationToken cancellationToken = default);
}
