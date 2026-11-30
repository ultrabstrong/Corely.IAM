using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Models.Extensions;

namespace Corely.IAM.UnitTests.Passkeys.Models.Extensions;

public class PasskeyAlgorithmExtensionsTests
{
    [Fact]
    public void Es256_AcceptsAP256Key_AndVerifiesItsDerSignature()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var data = RandomNumberGenerator.GetBytes(64);
        var signature = key.SignData(
            data,
            HashAlgorithmName.SHA256,
            DSASignatureFormat.Rfc3279DerSequence
        );

        Assert.True(PasskeyAlgorithm.Es256.AcceptsKey(key.ExportSubjectPublicKeyInfo()));
        Assert.True(
            PasskeyAlgorithm.Es256.Verifies(key.ExportSubjectPublicKeyInfo(), data, signature)
        );
        Assert.False(
            PasskeyAlgorithm.Es256.Verifies(
                key.ExportSubjectPublicKeyInfo(),
                [.. data, 0],
                signature
            )
        );
    }

    [Fact]
    public void Es256_RefusesAnotherCurve_AndAnRsaKey()
    {
        using var p384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        using var rsa = RSA.Create(2048);

        Assert.False(PasskeyAlgorithm.Es256.AcceptsKey(p384.ExportSubjectPublicKeyInfo()));
        Assert.False(PasskeyAlgorithm.Es256.AcceptsKey(rsa.ExportSubjectPublicKeyInfo()));
    }

    [Fact]
    public void Rs256_AcceptsA2048BitKey_AndVerifiesItsSignature()
    {
        using var key = RSA.Create(2048);
        var data = RandomNumberGenerator.GetBytes(64);
        var signature = key.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        Assert.True(PasskeyAlgorithm.Rs256.AcceptsKey(key.ExportSubjectPublicKeyInfo()));
        Assert.True(
            PasskeyAlgorithm.Rs256.Verifies(key.ExportSubjectPublicKeyInfo(), data, signature)
        );
    }

    [Fact]
    public void Rs256_RefusesAShortKey()
    {
        using var key = RSA.Create(1024);

        Assert.False(PasskeyAlgorithm.Rs256.AcceptsKey(key.ExportSubjectPublicKeyInfo()));
    }

    [Fact]
    public void AcceptsKey_RefusesBytesThatAreNotAKey() =>
        Assert.False(PasskeyAlgorithm.Es256.AcceptsKey(RandomNumberGenerator.GetBytes(91)));
}
