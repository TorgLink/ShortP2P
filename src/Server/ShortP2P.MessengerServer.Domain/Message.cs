namespace ShortP2P.MessengerServer.Domain;

/// <summary>Store-and-forward encrypted message. Ciphertext is opaque to the server.</summary>
public sealed class Message
{
    public required string MessageId { get; init; }

    public required string SrcNetworkId { get; init; }

    /// <summary>
    /// Primary target NetworkId (first expand target). Kept for 1:1 and index compatibility.
    /// </summary>
    public required string TgtNetworkId { get; init; }

    /// <summary>
    /// Optional multi-target expand list (§2 №38). When empty, only <see cref="TgtNetworkId"/> is used.
    /// Server does not store a group roster — only the caller-supplied target list.
    /// </summary>
    public IReadOnlyList<string> TgtNetworkIds { get; init; } = [];

    /// <summary>Creation time UTC.</summary>
    public required DateTime CreatedUtc { get; init; }

    /// <summary>Last update time UTC.</summary>
    public required DateTime UpdatedUtc { get; init; }

    /// <summary>Opaque ciphertext, base64.</summary>
    public required string EncryptedDataBase64 { get; init; }

    /// <summary>Transparent retention tag; missing/default is <see cref="RetentionClass.State"/>.</summary>
    public RetentionClass RetentionClass { get; init; } = RetentionClass.State;

    /// <summary>Optional group id for admission gate (TRL-102). Null = classic 1:1 put.</summary>
    public string? GroupId { get; init; }

    /// <summary>Resolved fan-out targets without consulting any server-side group roster.</summary>
    public IReadOnlyList<string> ResolveTargetNetworkIds()
    {
        if (TgtNetworkIds is { Count: > 0 })
            return TgtNetworkIds;

        return string.IsNullOrWhiteSpace(TgtNetworkId) ? [] : [TgtNetworkId];
    }
}
