using ShortP2P.MessengerServer.Domain;
using ShortP2P.MessengerServer.UseCases.Abstractions;

namespace ShortP2P.MessengerServer.UseCases.Retention;

/// <summary>Maps <see cref="RetentionClass"/> to server TTL cutoffs without inspecting ciphertext.</summary>
public static class RetentionPolicy
{
    /// <summary>Missing / unknown tags default to <see cref="RetentionClass.State"/> (§2 №47).</summary>
    public static RetentionClass Normalize(RetentionClass? value) =>
        value is RetentionClass.Ephemeral ? RetentionClass.Ephemeral : RetentionClass.State;

    public static RetentionClass Normalize(byte? value)
    {
        if (value is null)
            return RetentionClass.State;
        return value.Value == (byte)RetentionClass.Ephemeral
            ? RetentionClass.Ephemeral
            : RetentionClass.State;
    }

    public static TimeSpan Ttl(RetentionClass retentionClass, MessengerInboxOptions options) =>
        retentionClass == RetentionClass.Ephemeral
            ? options.EphemeralRetention
            : options.StateRetention;

    public static DateTime CutoffUtc(RetentionClass retentionClass, DateTime nowUtc, MessengerInboxOptions options) =>
        nowUtc - Ttl(retentionClass, options);

    public static bool IsWithinRetention(
        DateTime createdUtc,
        RetentionClass retentionClass,
        DateTime nowUtc,
        MessengerInboxOptions options) =>
        createdUtc >= CutoffUtc(retentionClass, nowUtc, options);

    public static bool IsWithinRetention(Message message, DateTime nowUtc, MessengerInboxOptions options) =>
        IsWithinRetention(message.CreatedUtc, Normalize(message.RetentionClass), nowUtc, options);

    public static bool IsWithinRetention(Blob blob, DateTime nowUtc, MessengerInboxOptions options) =>
        IsWithinRetention(blob.CreatedUtc, Normalize(blob.RetentionClass), nowUtc, options);
}
