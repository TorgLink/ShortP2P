namespace ShortP2P.Client.Groups.Transport;

/// <summary>
/// TRL-77 / §2 #39/#41: exactly one CR delivery receipt — first node OR any server.
/// Not N member receipts; no per-recipient UI counters.
/// </summary>
public enum GroupCrReceiptSource : byte
{
    FirstAcceptingNode = 1,
    AnyAvailableServer = 2
}

public sealed record GroupCrDeliveryReceipt(
    Guid ChangeRequestId,
    Guid GroupId,
    GroupCrReceiptSource Source,
    string? FromNetworkIdShort,
    DateTimeOffset RecordedUtc);

/// <summary>
/// Tracks at most one delivery receipt per ChangeRequestId.
/// Quorum votes are separate and must not go through this tracker.
/// </summary>
public sealed class GroupCrDeliveryReceiptTracker
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, GroupCrDeliveryReceipt> _byCr = new();

    /// <summary>
    /// Records the receipt if none exists yet. Returns true when this call stored the first receipt.
    /// Subsequent sources are ignored (exactly one).
    /// </summary>
    public bool TryRecordFirst(GroupCrDeliveryReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        lock (_gate)
        {
            if (_byCr.ContainsKey(receipt.ChangeRequestId))
                return false;
            _byCr[receipt.ChangeRequestId] = receipt;
            return true;
        }
    }

    public bool TryGet(Guid changeRequestId, out GroupCrDeliveryReceipt? receipt)
    {
        lock (_gate)
        {
            if (_byCr.TryGetValue(changeRequestId, out var existing))
            {
                receipt = existing;
                return true;
            }

            receipt = null;
            return false;
        }
    }

    /// <summary>UI v1: only a single overall delivered flag — never N-of-M counters (§2 #41).</summary>
    public bool HasSingleReceipt(Guid changeRequestId) => TryGet(changeRequestId, out _);

    public int Count
    {
        get
        {
            lock (_gate)
                return _byCr.Count;
        }
    }
}
