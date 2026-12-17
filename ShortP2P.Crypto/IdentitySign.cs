using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace ShortP2P.Crypto;

/// <summary>Ed25519 sign/verify for identity keys (group invite, CR, etc.).</summary>
public static class IdentitySign
{
    public const int SignatureLength = 64;

    public static byte[] Sign(IdentityPrivateKey privateKey, ReadOnlySpan<byte> data)
    {
        Require.NotNull(privateKey);
        var signer = new Ed25519Signer();
        signer.Init(true, new Ed25519PrivateKeyParameters(privateKey.Ed25519Seed, 0));
        signer.BlockUpdate(data.ToArray(), 0, data.Length);
        var sig = signer.GenerateSignature();
        if (sig.Length != SignatureLength)
            throw new InvalidOperationException($"Unexpected Ed25519 signature length {sig.Length}.");
        return sig;
    }

    public static bool Verify(IdentityPublicKey publicKey, ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature)
    {
        Require.NotNull(publicKey);
        if (signature.Length != SignatureLength)
            return false;
        var verifier = new Ed25519Signer();
        verifier.Init(false, new Ed25519PublicKeyParameters(publicKey.Ed25519Public, 0));
        var payload = data.ToArray();
        verifier.BlockUpdate(payload, 0, payload.Length);
        return verifier.VerifySignature(signature.ToArray());
    }
}
