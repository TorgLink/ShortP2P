using ShortP2P.Client.ChatMedia;
using ShortP2P.Client.Services;

namespace ShortP2P.Client.Groups.Transport;

/// <summary>
/// TRL-73: GroupSession fan-out planner — who to send to; multi-target put when server path (§2 #38).
/// Mesh: unicast only to known MeshIds (§2 #53). Does not own Actual State apply engine.
/// </summary>
public static class GroupFanOutPlanner
{
    /// <summary>Char-length estimate for an attachment stub on LoRa when the full body is rejected.</summary>
    public const int AttachmentStubEstimateChars = 32;

    public static GroupFanOutPlan Plan(
        Guid logicalPayloadId,
        GroupPayloadKind kind,
        string localNetworkIdShort,
        IEnumerable<GroupMemberTransportSnapshot> members,
        bool serverGloballyAvailable,
        ChatDeliveryPath senderPath = ChatDeliveryPath.Auto,
        int payloadCharCount = 0,
        int payloadByteCount = 0,
        ChatWireMessage? framedWire = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localNetworkIdShort);

        var retention = GroupChannelPolicy.DefaultRetentionClass(kind);
        var serverTargets = new List<string>();
        var udp = new List<GroupDirectPeerSend>();
        var bt = new List<GroupDirectPeerSend>();
        var mesh = new List<GroupMeshUnicast>();
        var rejected = new List<GroupFanOutRejection>();
        var stubs = new List<string>();

        foreach (var member in members)
        {
            if (string.IsNullOrWhiteSpace(member.NetworkIdShort))
                continue;
            if (ChatRepository.PeerNetworkIdsEqual(member.NetworkIdShort, localNetworkIdShort))
                continue;
            if (member.Status != GroupMemberTransportStatus.Active)
            {
                rejected.Add(new GroupFanOutRejection(member.NetworkIdShort,
                    $"Status={member.Status}; fan-out only to Active."));
                continue;
            }

            var channel = GroupChannelPolicy.SelectBestOutboundChannel(
                kind, member, payloadCharCount, payloadByteCount, serverGloballyAvailable, senderPath,
                framedWire);

            if (channel is null)
            {
                // Binary to mesh-only: try stub if stub is allowed on LoRa
                if (NeedsBodyOnThickChannel(kind)
                    && !string.IsNullOrWhiteSpace(member.MeshId)
                    && GroupChannelPolicy.Evaluate(GroupPayloadKind.MsgAttachmentStub,
                        GroupTransportChannel.LoRa, payloadCharCount: AttachmentStubEstimateChars).IsAllowed)
                {
                    mesh.Add(new GroupMeshUnicast(member.NetworkIdShort, member.MeshId!));
                    stubs.Add(member.NetworkIdShort);
                    continue;
                }

                rejected.Add(new GroupFanOutRejection(member.NetworkIdShort,
                    "No allowed channel for this payload and reachability."));
                continue;
            }

            switch (channel.Value)
            {
                case GroupTransportChannel.Server:
                    serverTargets.Add(member.NetworkIdShort);
                    break;
                case GroupTransportChannel.Udp:
                    udp.Add(new GroupDirectPeerSend(member.NetworkIdShort, GroupTransportChannel.Udp));
                    break;
                case GroupTransportChannel.Bluetooth:
                    bt.Add(new GroupDirectPeerSend(member.NetworkIdShort, GroupTransportChannel.Bluetooth));
                    break;
                case GroupTransportChannel.LoRa:
                    if (string.IsNullOrWhiteSpace(member.MeshId))
                    {
                        rejected.Add(new GroupFanOutRejection(member.NetworkIdShort,
                            "LoRa selected but MeshId unknown; no radio-broadcast in v1 (§2 #53)."));
                        break;
                    }

                    if (NeedsBodyOnThickChannel(kind))
                    {
                        mesh.Add(new GroupMeshUnicast(member.NetworkIdShort, member.MeshId));
                        stubs.Add(member.NetworkIdShort);
                    }
                    else
                    {
                        mesh.Add(new GroupMeshUnicast(member.NetworkIdShort, member.MeshId));
                    }

                    break;
            }
        }

        // §2 #38: one put with multi-target list — never N independent server puts from planner
        GroupServerMultiTargetPut? serverPut = serverTargets.Count == 0
            ? null
            : new GroupServerMultiTargetPut(serverTargets, retention);

        return new GroupFanOutPlan
        {
            LogicalPayloadId = logicalPayloadId,
            Kind = kind,
            RetentionClass = retention,
            ServerPut = serverPut,
            UdpSends = udp,
            BluetoothSends = bt,
            MeshUnicasts = mesh,
            Rejected = rejected,
            StubInsteadOfBodyNetworkIds = stubs
        };
    }

    private static bool NeedsBodyOnThickChannel(GroupPayloadKind kind) =>
        kind is GroupPayloadKind.MsgBinaryBody or GroupPayloadKind.MsgTransfer
            or GroupPayloadKind.MsgLongOrCompressedText or GroupPayloadKind.CrSnapshotOrAvatarBody
            or GroupPayloadKind.TechSenderKeyDistribution or GroupPayloadKind.UserInfo;
}
