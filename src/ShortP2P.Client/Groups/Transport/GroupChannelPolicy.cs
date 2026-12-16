using ShortP2P.Client.ChatMedia;
using ShortP2P.Client.Services;
using ShortP2P.MessengerServer.Contracts;

namespace ShortP2P.Client.Groups.Transport;

/// <summary>
/// TRL-74: channel policy matrix for MSG / CR / TECH (§13.3).
/// Respects Meshtastic binary bans (SHO-31 / ChatWireCodec.IsForbiddenOnMeshtastic) and size limits.
/// </summary>
public static class GroupChannelPolicy
{
    /// <summary>Same cap as <see cref="ChatP2PSession.MaxMeshtasticMessageChars"/> (SHO-29 / TRL-33).</summary>
    public const int MaxMeshtasticMessageChars = ChatP2PSession.MaxMeshtasticMessageChars;

    /// <summary>Server message API ciphertext cap: 256 KiB (<see cref="MessageLimits.MaxCiphertextBytes"/>).</summary>
    public const int MaxServerCiphertextBytes = MessageLimits.MaxCiphertextBytes;

    /// <summary>§2 #35: CR/approvals outrank outgoing MSG/attachments above this size (10 KiB).</summary>
    public const int CrPriorityOverAttachmentBytes = 10 * 1024;

    public static GroupPayloadPlane PlaneOf(GroupPayloadKind kind) => kind switch
    {
        GroupPayloadKind.MsgShortText or GroupPayloadKind.MsgLongOrCompressedText
            or GroupPayloadKind.MsgBinaryBody or GroupPayloadKind.MsgTransfer
            or GroupPayloadKind.MsgEditOrDeleteCompact or GroupPayloadKind.MsgAttachmentStub
            => GroupPayloadPlane.Msg,
        GroupPayloadKind.CrCompact or GroupPayloadKind.CrSnapshotOrAvatarBody
            or GroupPayloadKind.CrQuorumApprove
            => GroupPayloadPlane.Cr,
        GroupPayloadKind.TechCrDeliveryReceipt or GroupPayloadKind.TechLeaveNotice
            or GroupPayloadKind.TechSenderKeyDistribution or GroupPayloadKind.TechKeyOrMembershipHint
            or GroupPayloadKind.TechAlertCompact
            => GroupPayloadPlane.Tech,
        GroupPayloadKind.UserInfo => GroupPayloadPlane.Tech,
        _ => GroupPayloadPlane.Tech
    };

    /// <summary>Default RetentionClass for put tagging (§2 #47 / §14).</summary>
    public static GroupRetentionClass DefaultRetentionClass(GroupPayloadKind kind) => kind switch
    {
        GroupPayloadKind.MsgShortText or GroupPayloadKind.MsgLongOrCompressedText
            or GroupPayloadKind.MsgBinaryBody or GroupPayloadKind.MsgTransfer
            or GroupPayloadKind.MsgEditOrDeleteCompact or GroupPayloadKind.MsgAttachmentStub
            or GroupPayloadKind.TechCrDeliveryReceipt or GroupPayloadKind.TechAlertCompact
            => GroupRetentionClass.Ephemeral,
        // LeaveNotice / sender-key / CR / hints — State for catch-up (§14.2)
        _ => GroupRetentionClass.State
    };

    public static GroupChannelDecision Evaluate(
        GroupPayloadKind kind,
        GroupTransportChannel channel,
        int payloadCharCount = 0,
        int payloadByteCount = 0,
        ChatWireMessage? framedWire = null)
    {
        if (channel == GroupTransportChannel.Server && payloadByteCount > MaxServerCiphertextBytes)
            return GroupChannelDecision.MustNot(
                $"Ciphertext exceeds server limit ({MaxServerCiphertextBytes} bytes).");

        if (channel == GroupTransportChannel.LoRa)
            return EvaluateLoRa(kind, payloadCharCount, framedWire);

        return kind switch
        {
            GroupPayloadKind.MsgAttachmentStub when channel == GroupTransportChannel.Server
                => GroupChannelDecision.Prefer("stub origin on server"),
            GroupPayloadKind.CrCompact or GroupPayloadKind.CrQuorumApprove
                when channel == GroupTransportChannel.Server
                => GroupChannelDecision.Prefer("CR prefer server"),
            GroupPayloadKind.TechSenderKeyDistribution or GroupPayloadKind.TechKeyOrMembershipHint
                when channel == GroupTransportChannel.Server
                => GroupChannelDecision.Prefer("key sync prefer server"),
            GroupPayloadKind.TechLeaveNotice when channel == GroupTransportChannel.Server
                => GroupChannelDecision.Prefer("LeaveNotice State catch-up"),
            _ => GroupChannelDecision.May()
        };
    }

    private static GroupChannelDecision EvaluateLoRa(
        GroupPayloadKind kind,
        int payloadCharCount,
        ChatWireMessage? framedWire)
    {
        if (framedWire != null && ChatWireCodec.IsForbiddenOnMeshtastic(framedWire))
            return GroupChannelDecision.MustNot("SHO-31: framed binary/UserInfo forbidden on Meshtastic.");

        return kind switch
        {
            GroupPayloadKind.MsgBinaryBody or GroupPayloadKind.MsgTransfer
                or GroupPayloadKind.UserInfo or GroupPayloadKind.CrSnapshotOrAvatarBody
                or GroupPayloadKind.TechSenderKeyDistribution
                => GroupChannelDecision.MustNot("§13.3 MUST NOT full body / key distribution on LoRa."),

            GroupPayloadKind.MsgLongOrCompressedText
                => GroupChannelDecision.MustNot("Long / CompressedText MUST NOT on Meshtastic."),

            GroupPayloadKind.MsgShortText or GroupPayloadKind.MsgEditOrDeleteCompact
                or GroupPayloadKind.CrCompact or GroupPayloadKind.CrQuorumApprove
                or GroupPayloadKind.TechLeaveNotice or GroupPayloadKind.TechAlertCompact
                or GroupPayloadKind.TechKeyOrMembershipHint or GroupPayloadKind.MsgAttachmentStub
                => payloadCharCount > MaxMeshtasticMessageChars
                    ? GroupChannelDecision.MustNot(
                        $"Meshtastic text/CR/TECH capped at {MaxMeshtasticMessageChars} chars.")
                    : GroupChannelDecision.May(),

            // §2 #39: do not require a separate Mesh receipt when one already exists from node/server
            GroupPayloadKind.TechCrDeliveryReceipt
                => GroupChannelDecision.MustNot(
                    "Mesh CR receipt not required when node/server receipt exists (§2 #39)."),

            _ => GroupChannelDecision.MustNot("Payload kind not allowed on LoRa in v1.")
        };
    }

    /// <summary>
    /// Best outbound channel among those available for this recipient and payload (§13.5).
    /// Preference: Server → Udp → Bluetooth → LoRa (same order as catch-up when Auto).
    /// </summary>
    public static GroupTransportChannel? SelectBestOutboundChannel(
        GroupPayloadKind kind,
        GroupMemberTransportSnapshot member,
        int payloadCharCount,
        int payloadByteCount,
        bool serverGloballyAvailable,
        ChatDeliveryPath senderPath,
        ChatWireMessage? framedWire = null)
    {
        IEnumerable<GroupTransportChannel> candidates = senderPath == ChatDeliveryPath.Mesh
            ? MeshOnlyCandidates(member)
            : AutoCandidates(member, serverGloballyAvailable);

        foreach (var channel in candidates)
        {
            var decision = Evaluate(kind, channel, payloadCharCount, payloadByteCount, framedWire);
            if (decision.IsAllowed)
                return channel;
        }

        return null;
    }

    private static IEnumerable<GroupTransportChannel> AutoCandidates(
        GroupMemberTransportSnapshot member,
        bool serverGloballyAvailable)
    {
        if (serverGloballyAvailable && member.ServerReachable)
            yield return GroupTransportChannel.Server;
        if (member.HasUdpEndpoint)
            yield return GroupTransportChannel.Udp;
        if (member.HasBluetoothEndpoint)
            yield return GroupTransportChannel.Bluetooth;
        if (!string.IsNullOrWhiteSpace(member.MeshId))
            yield return GroupTransportChannel.LoRa;
    }

    private static IEnumerable<GroupTransportChannel> MeshOnlyCandidates(GroupMemberTransportSnapshot member)
    {
        // Manual Mesh: outbound restricted; still unicast-only to known MeshId (§2 #53).
        if (!string.IsNullOrWhiteSpace(member.MeshId))
            yield return GroupTransportChannel.LoRa;
    }
}
