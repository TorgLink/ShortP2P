using ShortP2P.MessengerServer.Contracts.Dtos;
using ShortP2P.MessengerServer.Contracts.Dtos.Calls;
using ShortP2P.TrustSystem;

namespace ShortP2P.MessengerServer.Contracts;

/// <summary>
/// Messenger server HTTPS operations.
/// Client implementation: <c>ShortP2P.MessengerServer.Http.MessengerServerApiClient</c>.
/// </summary>
public interface IMessengerServerApi
{
    /// <summary>POST <see cref="ApiRoutes.Register"/> — register client (nick, networkId, password, deviceId).</summary>
    Task RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.Login"/> — authorize by networkId, password and deviceId.</summary>
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.ChangeVisibility"/> — set search visibility for the authenticated client.</summary>
    Task ChangeVisibilityAsync(ChangeVisibilityRequest request, CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.ServerCertificate"/> — server TLS certificate fingerprint.</summary>
    Task<ServerCertificateResponse> GetServerCertificateAsync(CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.Chats"/> — chats for the given networkId.</summary>
    Task<IReadOnlyList<ChatDto>> GetChatsAsync(GetChatsRequest request, CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.ChatRequests"/> — request a new chat with target subscriber.</summary>
    Task CreateChatRequestAsync(ChatRequestCreateRequest request, CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.Messages"/> — send an encrypted message.</summary>
    Task SendMessageAsync(MessageDto message, CancellationToken cancellationToken = default);

    /// <summary>
    /// POST <see cref="ApiRoutes.Forward"/> — ephemeral peer-profile forward (0x44/0x45) to an online peer.
    /// </summary>
    Task ForwardAsync(ForwardRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// PUT <see cref="ApiRoutes.Blobs"/>/{blobId} — store an opaque encrypted attachment (same envelope as messages).
    /// </summary>
    Task PutBlobAsync(
        string blobId,
        string targetNetworkId,
        ReadOnlyMemory<byte> ciphertext,
        CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.Blobs"/>/{blobId} — download opaque ciphertext.</summary>
    Task<byte[]> GetBlobAsync(string blobId, CancellationToken cancellationToken = default);

    /// <summary>DELETE <see cref="ApiRoutes.Blobs"/>/{blobId} — remove blob after successful receipt.</summary>
    Task DeleteBlobAsync(string blobId, CancellationToken cancellationToken = default);

    /// <summary>
    /// PUT <see cref="ApiRoutes.Blobs"/>/{blobId}/chunks/{index} — store one ciphertext chunk of a bot attachment.
    /// </summary>
    Task PutBlobChunkAsync(
        string blobId,
        int chunkIndex,
        string targetNetworkId,
        int totalChunks,
        long totalBytes,
        ReadOnlyMemory<byte> ciphertext,
        CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.Blobs"/>/{blobId}/chunks — indexes already stored.</summary>
    Task<BlobChunkManifestDto> GetBlobChunkManifestAsync(string blobId, CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.Blobs"/>/{blobId}/chunks/{index} — one ciphertext chunk.</summary>
    Task<byte[]> GetBlobChunkAsync(string blobId, int chunkIndex, CancellationToken cancellationToken = default);

    /// <summary>
    /// POST <see cref="ApiRoutes.MessageReceipts"/> — submit a delivery receipt (deletes this device's inbox copy).
    /// Set <see cref="Dtos.DeliveryReceiptRequest.NotifySender"/> to false to discard without a sender ticket.
    /// </summary>
    Task SubmitDeliveryReceiptAsync(DeliveryReceiptRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// GET <see cref="ApiRoutes.MessageReceipts"/> — all delivery receipts for the current client's networkId.
    /// </summary>
    Task<IReadOnlyList<DeliveryReceiptDto>> GetDeliveryReceiptsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// GET <see cref="ApiRoutes.EventsPoll"/> — long-poll inbox (messages + chat requests) for this device.
    /// </summary>
    Task<EventsPollResponse> PollEventsAsync(
        int? timeoutSeconds = null,
        CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.Clients"/> — registered clients with online/offline status.</summary>
    Task<IReadOnlyList<ClientPresenceDto>> GetClientsAsync(CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.Bots"/> — registered bots (public fields only).</summary>
    Task<IReadOnlyList<BotCatalogDto>> GetBotsAsync(CancellationToken cancellationToken = default);

    /// <summary>GET /bots/{botNetworkId}/version — bot network id and version (JWT).</summary>
    Task<BotVersionDto> GetBotVersionAsync(string botNetworkId, CancellationToken cancellationToken = default);

    /// <summary>GET /bots/{botNetworkId}/commands — bot network id and command list (JWT).</summary>
    Task<BotCommandsDto> GetBotCommandsAsync(string botNetworkId, CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.ServerTechPower"/> — host TotalPower (anonymous).</summary>
    Task<ServerPowerResponse> GetPowerAsync(CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.ServerTechFreePowers"/> — host FreePowers % (anonymous).</summary>
    Task<ServerFreePowersResponse> GetFreePowersAsync(CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.ServerTechPing"/> — liveness (anonymous, 200 OK).</summary>
    Task PingAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// GET <see cref="ApiRoutes.TrustAskRating"/> — report a known server (added at 0.8 if new)
    /// and receive this host's ratings of all known peers.
    /// </summary>
    Task<IReadOnlyList<ServerRatingDto>> AskRatingAsync(
        string serverIp,
        int serverPort,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// GET <see cref="ApiRoutes.TrustAskServers"/> — peers with rating ≥ 0.3.
    /// </summary>
    Task<IReadOnlyList<ServerRatingDto>> AskServersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// POST <see cref="ApiRoutes.TrustClaim"/> — complain about another server (not this host).
    /// </summary>
    Task ClaimServerAsync(
        string serverIp,
        int serverPort,
        ServerClaimReason reason,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// POST <see cref="ApiRoutes.BotClientWaitForMessages"/> — long-poll encrypted bot → client messages.
    /// </summary>
    Task<BotWaitForMessagesResponse> WaitForBotMessagesAsync(
        BotWaitForMessagesRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// POST <see cref="ApiRoutes.BotClientSendMessage"/> — deliver one encrypted client → bot message.
    /// </summary>
    Task<BotSendMessageResponse> SendMessageToBotAsync(
        BotSendMessageRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// POST <see cref="ApiRoutes.BotClientReceipts"/> — confirm receipt; server drops the bot → client copy.
    /// </summary>
    Task SubmitBotMessageReceiptAsync(
        BotMessageReceiptRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// POST <see cref="ApiRoutes.BotClaim"/> — complain about a registered bot (JWT).
    /// Rating changes are applied by the hourly antifraud service.
    /// </summary>
    Task ClaimBotAsync(ClaimBotRequest request, CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.GroupsQuorumOpen"/> — open ApproveMember quorum (TRL-102).</summary>
    Task OpenGroupQuorumAsync(OpenGroupQuorumRequest request, CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.GroupsQuorumVote"/> — encrypted vote + tally metadata (TRL-102).</summary>
    Task<GroupQuorumStatusDto> SubmitGroupVoteAsync(
        SubmitGroupVoteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.GroupsQuorumStatus"/> — quorum status (TRL-102).</summary>
    Task<GroupQuorumStatusDto> GetGroupQuorumStatusAsync(
        string groupId,
        string crId,
        CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.GroupsAdmission"/> — upsert admission (TRL-102).</summary>
    Task UpsertGroupAdmissionAsync(
        UpsertGroupAdmissionRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.GroupsAdmissionLookup"/> — lookup admission (TRL-102).</summary>
    Task<GroupAdmissionDto> GetGroupAdmissionAsync(
        string groupId,
        string networkId,
        CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.CallInvite"/> — invite a user to a server-relayed call.</summary>
    Task<CallStateResponse> InviteCallAsync(
        CallInviteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.CallPending"/> — pending call invites for the current user.</summary>
    Task<IReadOnlyList<CallInviteDto>> GetPendingCallsAsync(CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.CallAccept"/> — accept a call and reserve a relay.</summary>
    Task<CallStateResponse> AcceptCallAsync(
        CallAcceptRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.CallReject"/> — reject a pending call.</summary>
    Task<CallStateResponse> RejectCallAsync(
        CallRejectRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.CallState"/> — current state of a call for one participant.</summary>
    Task<CallStateResponse> GetCallStateAsync(
        string callId,
        CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.CallEnd"/> — end the call and release the relay.</summary>
    Task<CallStateResponse> EndCallAsync(
        string callId,
        CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.CallRate"/> — propose a symmetric target bitrate.</summary>
    Task<CallStateResponse> ChangeCallRateAsync(
        CallRateChangeRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>POST <see cref="ApiRoutes.CallRecording"/> — start or stop recording for this participant.</summary>
    Task<CallStateResponse> SetCallRecordingAsync(
        CallRecordingRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>GET <see cref="ApiRoutes.ServerTechRelayCapacity"/> — aggregate relay capacity snapshot.</summary>
    Task<ServerRelayCapacityResponse> GetRelayCapacityAsync(CancellationToken cancellationToken = default);
}
