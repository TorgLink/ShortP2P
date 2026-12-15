using ShortP2P.Client.Groups.Wire;
using ShortP2P.MessengerServer.Contracts;
using ShortP2P.MessengerServer.Contracts.Dtos;

namespace ShortP2P.Client.Groups.Retention;

/// <summary>
/// Client-side helpers to tag put payloads with <see cref="RetentionClass"/>.
/// Server purge is owned by the infra agent; this only sets the wire field.
/// </summary>
public static class RetentionClassTagging
{
    public static RetentionClass ForChangeRequest => RetentionClass.State;
    public static RetentionClass ForQuorumApproval => RetentionClass.State;
    public static RetentionClass ForActualStateSnapshot => RetentionClass.State;
    public static RetentionClass ForSenderKeyDistribution => RetentionClass.State;
    public static RetentionClass ForLeaveNotice => RetentionClass.State;

    public static RetentionClass ForGroupMessage(GroupMsgKind kind) => kind switch
    {
        GroupMsgKind.Add or GroupMsgKind.Edit or GroupMsgKind.Delete => RetentionClass.Ephemeral,
        _ => RetentionClass.Ephemeral
    };

    public static RetentionClass ForFeedAttachmentBlob => RetentionClass.Ephemeral;

    /// <summary>Default when the field is absent on an older put (server-side rule mirrored for clients).</summary>
    public static RetentionClass ResolveOrDefault(RetentionClass? value) =>
        value ?? RetentionClass.State;

    public static MessageDto WithRetentionClass(MessageDto message, RetentionClass retentionClass)
    {
        Require.NotNull(message);
        return new MessageDto
        {
            MessageId = message.MessageId,
            SrcNetworkId = message.SrcNetworkId,
            TgtNetworkId = message.TgtNetworkId,
            TgtNetworkIds = message.TgtNetworkIds,
            CreatedUtc = message.CreatedUtc,
            UpdatedUtc = message.UpdatedUtc,
            EncryptedDataBase64 = message.EncryptedDataBase64,
            RetentionClass = (byte)retentionClass
        };
    }
}
