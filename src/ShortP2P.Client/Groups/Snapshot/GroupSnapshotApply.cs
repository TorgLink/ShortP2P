using ShortP2P.Client.Groups.Engine;
using ShortP2P.Client.Groups.Models;
using ShortP2P.Client.Groups.Persistence;

namespace ShortP2P.Client.Groups.Snapshot;

/// <summary>Applies a validated Actual State snapshot dump as local source of truth.</summary>
public sealed class GroupSnapshotApply(IGroupActualStateRepository actualState)
{
    private readonly IGroupActualStateRepository _actualState =
        actualState ?? throw new ArgumentNullException(nameof(actualState));

    public async Task<GroupApplyResult> ApplyValidatedAsync(
        int userId,
        GroupActualStateSnapshot snapshot,
        IReadOnlySet<string> recentlyPingedHumanNetworkIds,
        string? initiatorNetworkIdForN,
        Func<string, byte[], byte[], bool> verifySignature,
        CancellationToken cancellationToken = default)
    {
        Require.NotNull(snapshot);
        if (!GroupActualStateSnapshotCodec.TryValidateForApply(
                snapshot,
                recentlyPingedHumanNetworkIds,
                initiatorNetworkIdForN,
                verifySignature,
                out var reject))
            return GroupApplyResult.Rejected(reject ?? "Snapshot rejected.");

        var state = GroupActualStateSnapshotCodec.ToActualState(snapshot, userId);
        await _actualState.SaveAsync(state, cancellationToken).ConfigureAwait(false);
        return GroupApplyResult.Applied();
    }
}
