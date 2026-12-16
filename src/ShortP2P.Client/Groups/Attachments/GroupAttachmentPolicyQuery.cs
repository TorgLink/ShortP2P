using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Persistence;

namespace ShortP2P.Client.Groups.Attachments;

/// <summary>Actual State-backed <see cref="IGroupAttachmentPolicyQuery"/>.</summary>
public sealed class GroupAttachmentPolicyQuery(IGroupActualStateRepository states) : IGroupAttachmentPolicyQuery
{
    private readonly IGroupActualStateRepository _states =
        states ?? throw new ArgumentNullException(nameof(states));

    public async Task<AttachmentPolicy?> GetAttachmentPolicyAsync(
        int userId,
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        var state = await _states.GetAsync(userId, groupId, cancellationToken).ConfigureAwait(false);
        return state?.AttachmentPolicy.Clone();
    }
}
