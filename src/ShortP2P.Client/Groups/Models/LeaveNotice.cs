namespace ShortP2P.Client.Groups.Models;

/// <summary>TECH LeaveNotice — not a CR; no quorum. Owner Leave without ChangeOwner is rejected.</summary>
public sealed class LeaveNotice
{
    public required Guid NoticeId { get; init; }
    public required Guid GroupId { get; init; }
    public required string NetworkId { get; init; }
    public string Fingerprint { get; set; } = "";
    public required DateTime TimestampUtc { get; init; }
}
