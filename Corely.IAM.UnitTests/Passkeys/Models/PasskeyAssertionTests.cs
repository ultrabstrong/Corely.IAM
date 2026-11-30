using Corely.IAM.Passkeys.Entities;
using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.UnitTests.Passkeys.Models;

public class PasskeyAssertionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsSignedBy_IsTrue_ForTheStoredKey(bool es256)
    {
        using var authenticator = es256 ? FakeAuthenticator.Es256() : FakeAuthenticator.Rs256();
        var assertion = authenticator.Assert("challenge");

        Assert.True(assertion.IsSignedBy(PasskeyOf(authenticator), SignedBytesOf(assertion)));
    }

    [Fact]
    public void IsSignedBy_IsFalse_ForAnotherKey()
    {
        using var authenticator = FakeAuthenticator.Es256();
        using var other = FakeAuthenticator.Es256();
        var assertion = authenticator.Assert("challenge");

        Assert.False(assertion.IsSignedBy(PasskeyOf(other), SignedBytesOf(assertion)));
    }

    [Fact]
    public void IsSignedBy_IsFalse_ForOtherSignedBytes()
    {
        using var authenticator = FakeAuthenticator.Es256();
        var assertion = authenticator.Assert("challenge");

        Assert.False(
            assertion.IsSignedBy(
                PasskeyOf(authenticator),
                SignedBytesOf(authenticator.Assert("another"))
            )
        );
    }

    [Fact]
    public void IsSignedBy_IsFalse_ForASignatureThatIsNotBase64Url()
    {
        using var authenticator = FakeAuthenticator.Es256();
        var assertion = authenticator.Assert("challenge");

        Assert.False(
            (assertion with { Signature = "not base64url!" }).IsSignedBy(
                PasskeyOf(authenticator),
                SignedBytesOf(assertion)
            )
        );
    }

    private static PasskeyEntity PasskeyOf(FakeAuthenticator authenticator) =>
        new()
        {
            CredentialId = authenticator.CredentialId,
            PublicKey = authenticator.PublicKey,
            Algorithm = authenticator.Algorithm,
        };

    private static byte[] SignedBytesOf(PasskeyAssertion assertion) =>
        AuthenticatorData
            .Parse(assertion.AuthenticatorData)!
            .SignedBytes(ClientData.Parse(assertion.ClientDataJson)!);
}
