using ShortP2P.MessengerServer.Domain;

namespace ShortP2P.MessengerServer.UseCases.Blobs;

public sealed record PutBlobCommand(
    string BlobId,
    string SrcNetworkId,
    string TgtNetworkId,
    byte[] Ciphertext,
    RetentionClass? RetentionClass = null);
