namespace ShortP2P.MessengerServer.Contracts.Dtos;

/// <summary>
/// One member vote: encrypted body for catch-up plus clear metadata for server tally (TRL-102).
/// </summary>
public sealed class SubmitGroupVoteRequest
{
    public required string GroupId { get; init; }
    public required string CrId { get; init; }
    public required string VoterNetworkId { get; init; }
    public required bool Approve { get; init; }
    /// <summary>Opaque sealed vote ciphertext (base64). Server stores; does not decrypt.</summary>
    public required string EncryptedVoteBase64 { get; init; }
    public DateTime CreatedUtc { get; init; }
}
