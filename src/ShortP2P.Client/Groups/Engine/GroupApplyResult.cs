namespace ShortP2P.Client.Groups.Engine;

public enum GroupApplyOutcome
{
    Applied = 0,
    PendingQuorum = 1,
    Rejected = 2,
    Expired = 3,
    IgnoredDuplicate = 4
}

public sealed class GroupApplyResult
{
    public required GroupApplyOutcome Outcome { get; init; }
    public string? Reason { get; init; }
    public bool RequiresSenderKeyReshare { get; init; }

    public static GroupApplyResult Applied(bool requiresSenderKeyReshare = false) =>
        new() { Outcome = GroupApplyOutcome.Applied, RequiresSenderKeyReshare = requiresSenderKeyReshare };

    public static GroupApplyResult Pending(string? reason = null) =>
        new() { Outcome = GroupApplyOutcome.PendingQuorum, Reason = reason };

    public static GroupApplyResult Rejected(string reason) =>
        new() { Outcome = GroupApplyOutcome.Rejected, Reason = reason };

    public static GroupApplyResult Expired(string? reason = null) =>
        new() { Outcome = GroupApplyOutcome.Expired, Reason = reason };

    public static GroupApplyResult Duplicate() =>
        new() { Outcome = GroupApplyOutcome.IgnoredDuplicate };
}
