using Corely.IAM.Passkeys.Entities;
using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.UnitTests.Passkeys.Models;

public class PasskeyAttestationTests
{
    [Fact]
    public void MatchesCredentialIn_IsTrue_ForTheIdInTheData()
    {
        using var authenticator = FakeAuthenticator.Es256();
        var attestation = authenticator.Attest("challenge");

        Assert.True(attestation.MatchesCredentialIn(DataOf(attestation)));
    }

    [Fact]
    public void MatchesCredentialIn_IsFalse_ForAnotherId()
    {
        using var authenticator = FakeAuthenticator.Es256();
        using var other = FakeAuthenticator.Es256();
        var attestation = authenticator.Attest("challenge") with
        {
            CredentialId = other.CredentialId,
        };

        Assert.False(attestation.MatchesCredentialIn(DataOf(authenticator.Attest("challenge"))));
    }

    [Fact]
    public void MatchesCredentialIn_IsFalse_ForANonCanonicalSpelling()
    {
        using var authenticator = FakeAuthenticator.Es256();
        var attestation = authenticator.Attest("challenge");

        Assert.False(
            (
                attestation with
                {
                    CredentialId = attestation.CredentialId + "=",
                }
            ).MatchesCredentialIn(DataOf(attestation))
        );
    }

    [Fact]
    public void MatchesCredentialIn_IsFalse_WhenTheDataCarriesNoCredential()
    {
        using var authenticator = FakeAuthenticator.Es256();
        var data = AuthenticatorData.Parse(
            authenticator.AuthenticatorData(
                FakeAuthenticator.RP_ID,
                FakeAuthenticator.USER_PRESENT,
                false
            )
        )!;

        Assert.False(authenticator.Attest("challenge").MatchesCredentialIn(data));
    }

    [Fact]
    public void MatchesCredentialIn_IsFalse_ForAnIdOverTheLimit()
    {
        using var authenticator = FakeAuthenticator.Es256();
        var tooLong = System.Buffers.Text.Base64Url.EncodeToString(
            new byte[PasskeyEntity.CREDENTIAL_ID_MAX_BYTES + 1]
        );

        Assert.False(
            (authenticator.Attest("challenge") with { CredentialId = tooLong }).MatchesCredentialIn(
                DataOf(authenticator.Attest("challenge"))
            )
        );
    }

    [Fact]
    public void HasAcceptedKey_IsTrue_ForEs256AndRs256()
    {
        using var es256 = FakeAuthenticator.Es256();
        using var rs256 = FakeAuthenticator.Rs256();

        Assert.True(es256.Attest("challenge").HasAcceptedKey());
        Assert.True(rs256.Attest("challenge").HasAcceptedKey());
    }

    [Fact]
    public void HasAcceptedKey_IsFalse_ForAnUnknownAlgorithm()
    {
        using var authenticator = FakeAuthenticator.Es256();

        Assert.False((authenticator.Attest("challenge") with { Algorithm = -8 }).HasAcceptedKey());
    }

    [Fact]
    public void HasAcceptedKey_IsFalse_WhenTheKeyIsNotOfTheAlgorithm()
    {
        using var es256 = FakeAuthenticator.Es256();
        using var rs256 = FakeAuthenticator.Rs256();

        Assert.False(
            (es256.Attest("challenge") with { PublicKey = rs256.PublicKey }).HasAcceptedKey()
        );
    }

    [Fact]
    public void HasAcceptedKey_IsFalse_ForAKeyOverTheLimit()
    {
        using var authenticator = FakeAuthenticator.Es256();
        var tooLong = new string('A', PasskeyEntity.PUBLIC_KEY_MAX_LENGTH + 1);

        Assert.False(
            (authenticator.Attest("challenge") with { PublicKey = tooLong }).HasAcceptedKey()
        );
    }

    [Fact]
    public void HasAcceptedKey_IsFalse_ForAKeyThatIsNotBase64Url()
    {
        using var authenticator = FakeAuthenticator.Es256();

        Assert.False(
            (
                authenticator.Attest("challenge") with
                {
                    PublicKey = "not base64url!",
                }
            ).HasAcceptedKey()
        );
    }

    private static AuthenticatorData DataOf(PasskeyAttestation attestation) =>
        AuthenticatorData.Parse(attestation.AuthenticatorData)!;
}
