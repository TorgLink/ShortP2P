namespace ShortP2P.MessengerServer.Domain;

/// <summary>
/// Transparent client retention tag for store-and-forward bodies.
/// Server purge uses <c>CreatedUtc</c> + this class only and never reads ciphertext.
/// Missing tag defaults to <see cref="State"/>.
/// </summary>
public enum RetentionClass : byte
{
    /// <summary>Actual State / CR / sender-key distribution plane. TTL ≤ 6 months.</summary>
    State = 0,

    /// <summary>Group feed MSG Add/Edit/Delete and feed attachment blobs. TTL ≤ 1 day.</summary>
    Ephemeral = 1
}
