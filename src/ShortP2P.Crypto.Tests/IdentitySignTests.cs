using ShortP2P.Crypto;

namespace ShortP2P.Crypto.Tests;

public class IdentitySignTests
{
    [Fact]
    public void Sign_and_verify_round_trip()
    {
        var kp = P2PCrypto.GenerateKeyPair();
        var data = "group-invite-body"u8.ToArray();
        var sig = IdentitySign.Sign(kp.PrivateKey, data);
        Assert.Equal(IdentitySign.SignatureLength, sig.Length);
        Assert.True(IdentitySign.Verify(kp.PublicKey, data, sig));
    }

    [Fact]
    public void Verify_rejects_tampered_payload()
    {
        var kp = P2PCrypto.GenerateKeyPair();
        var data = "group-invite-body"u8.ToArray();
        var sig = IdentitySign.Sign(kp.PrivateKey, data);
        data[0] ^= 0xFF;
        Assert.False(IdentitySign.Verify(kp.PublicKey, data, sig));
    }

    [Fact]
    public void Verify_rejects_other_key()
    {
        var a = P2PCrypto.GenerateKeyPair();
        var b = P2PCrypto.GenerateKeyPair();
        var data = "payload"u8.ToArray();
        var sig = IdentitySign.Sign(a.PrivateKey, data);
        Assert.False(IdentitySign.Verify(b.PublicKey, data, sig));
    }
}
