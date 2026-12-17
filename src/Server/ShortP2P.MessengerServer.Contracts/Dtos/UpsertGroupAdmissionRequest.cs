namespace ShortP2P.MessengerServer.Contracts.Dtos;

/// <summary>Bootstrap or explicit admission upsert (e.g. group owner on create).</summary>
public sealed class UpsertGroupAdmissionRequest
{
    public required string GroupId { get; init; }
    public required string NetworkId { get; init; }
    public required GroupAdmissionStatusDto Status { get; init; }
    /// <summary>Owner | Admin | Member — opaque role hint for gate of admin CR.</summary>
    public string? Role { get; init; }
}
