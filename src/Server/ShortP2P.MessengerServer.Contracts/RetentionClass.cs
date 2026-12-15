namespace ShortP2P.MessengerServer.Contracts;

/// <summary>
/// Transparent server retention tag for group (and future) put bodies.
/// Server purge uses this + CreatedUtc only; it does not read ciphertext or roster.
/// Absent tag → treat as <see cref="State"/>.
/// </summary>
public enum RetentionClass : byte
{
    /// <summary>Actual State / CR / approvals / sender-key distribution. TTL ≤ 6 months.</summary>
    State = 0,

    /// <summary>MSG Add/Edit/Delete, feed stubs/blobs, short feed TECH. TTL ≤ 1 day.</summary>
    Ephemeral = 1
}
