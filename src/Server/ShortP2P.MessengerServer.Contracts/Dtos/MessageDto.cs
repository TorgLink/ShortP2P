namespace ShortP2P.MessengerServer.Contracts.Dtos;

/// <summary>Store-and-forward encrypted message. Server does not decrypt EncryptedData.</summary>
public sealed class MessageDto
{
    public required string MessageId { get; init; }

    public required string SrcNetworkId { get; init; }

    /// <summary>Single-target NetworkId (1:1). Optional when <see cref="TgtNetworkIds"/> is set.</summary>
    public string? TgtNetworkId { get; init; }

    /// <summary>
    /// Multi-target expand list (§2 №38). One put + list of NetworkIds; server fans out to device inboxes.
    /// Server does not store a group roster.
    /// </summary>
    public string[]? TgtNetworkIds { get; init; }

    /// <summary>Creation time UTC.</summary>
    public required DateTime CreatedUtc { get; init; }

    /// <summary>Last update time UTC.</summary>
    public required DateTime UpdatedUtc { get; init; }

    /// <summary>Opaque ciphertext, base64.</summary>
    public required string EncryptedDataBase64 { get; init; }

    /// <summary>
    /// Transparent retention tag: State=0, Ephemeral=1. Missing defaults to State on the server.
    /// </summary>
    public byte? RetentionClass { get; init; }
}
