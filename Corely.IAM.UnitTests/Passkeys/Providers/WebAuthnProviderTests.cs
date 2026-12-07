using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using Corely.IAM.Passkeys.Entities;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Providers;

namespace Corely.IAM.UnitTests.Passkeys.Providers;

public class WebAuthnProviderTests
{
    private const string CHALLENGE = "challenge-value";

    private readonly WebAuthnProvider _provider = new();
    private readonly PasskeyRelyingParty _relyingParty = new(FakeAuthenticator.RP_ID, "Example");

    private static PasskeyEntity Stored(FakeAuthenticator authenticator, long signCount = 0) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            UserId = Guid.CreateVersion7(),
            CredentialId = authenticator.CredentialId,
            PublicKey = authenticator.PublicKey,
            Algorithm = authenticator.Algorithm,
            SignCount = signCount,
            Name = "Laptop",
            Transports = "internal,usb",
        };

    [Fact]
    public void CreateChallenge_IsThirtyTwoRandomBytes()
    {
        var first = _provider.CreateChallenge();

        Assert.Equal(
            PasskeyChallengeEntity.CHALLENGE_BYTES,
            Base64Url.DecodeFromChars(first).Length
        );
        Assert.NotEqual(first, _provider.CreateChallenge());
    }

    [Fact]
    public void CreationOptions_AskForADiscoverableCredential_AndExcludeExistingOnes()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var json = _provider.CreationOptionsJson(
            _relyingParty,
            "handle",
            "user",
            "user@example.com",
            CHALLENGE,
            300,
            [Stored(authenticator)]
        );

        var root = JsonDocument.Parse(json).RootElement;
        Assert.Equal(FakeAuthenticator.RP_ID, root.GetProperty("rp").GetProperty("id").GetString());
        Assert.Equal("handle", root.GetProperty("user").GetProperty("id").GetString());
        Assert.Equal(CHALLENGE, root.GetProperty("challenge").GetString());
        Assert.Equal(300000, root.GetProperty("timeout").GetInt32());
        Assert.Equal("none", root.GetProperty("attestation").GetString());
        var selection = root.GetProperty("authenticatorSelection");
        Assert.Equal("required", selection.GetProperty("residentKey").GetString());
        Assert.True(selection.GetProperty("requireResidentKey").GetBoolean());
        Assert.Equal(
            [-7, -257],
            root.GetProperty("pubKeyCredParams")
                .EnumerateArray()
                .Select(p => p.GetProperty("alg").GetInt32())
        );
        var excluded = root.GetProperty("excludeCredentials").EnumerateArray().Single();
        Assert.Equal(authenticator.CredentialId, excluded.GetProperty("id").GetString());
        Assert.Equal(
            ["internal", "usb"],
            excluded.GetProperty("transports").EnumerateArray().Select(t => t.GetString())
        );
    }

    [Fact]
    public void RequestOptions_AllowOnlyTheGivenCredentials()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var root = JsonDocument
            .Parse(
                _provider.RequestOptionsJson(_relyingParty, CHALLENGE, 60, [Stored(authenticator)])
            )
            .RootElement;

        Assert.Equal(FakeAuthenticator.RP_ID, root.GetProperty("rpId").GetString());
        Assert.Equal(CHALLENGE, root.GetProperty("challenge").GetString());
        Assert.Equal(
            authenticator.CredentialId,
            root.GetProperty("allowCredentials")
                .EnumerateArray()
                .Single()
                .GetProperty("id")
                .GetString()
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CheckAttestation_AcceptsAValidAttestation(bool es256)
    {
        using var authenticator = es256 ? FakeAuthenticator.Es256() : FakeAuthenticator.Rs256();
        authenticator.SignCount = 3;

        var result = _provider.CheckAttestation(
            authenticator.Attest(CHALLENGE),
            CHALLENGE,
            _relyingParty
        );

        Assert.True(result.IsValid);
        Assert.Equal(3u, result.SignCount);
        Assert.True(result.UserVerified);
    }

    [Fact]
    public void CheckAttestation_Refuses_WhenTheChallengeDiffers()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var result = _provider.CheckAttestation(
            authenticator.Attest("other"),
            CHALLENGE,
            _relyingParty
        );

        Assert.Equal(PasskeyCheckResultCode.InvalidClientDataError, result.ResultCode);
    }

    [Fact]
    public void CheckAttestation_Refuses_AnAssertionsClientData()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var result = _provider.CheckAttestation(
            authenticator.Attest(CHALLENGE, type: "webauthn.get"),
            CHALLENGE,
            _relyingParty
        );

        Assert.Equal(PasskeyCheckResultCode.InvalidClientDataError, result.ResultCode);
    }

    [Fact]
    public void CheckAttestation_Refuses_AnotherOrigin()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var result = _provider.CheckAttestation(
            authenticator.Attest(CHALLENGE, origin: "https://evil.test"),
            CHALLENGE,
            _relyingParty
        );

        Assert.Equal(PasskeyCheckResultCode.InvalidClientDataError, result.ResultCode);
    }

    [Fact]
    public void CheckAttestation_Refuses_AnotherRelyingParty()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var result = _provider.CheckAttestation(
            authenticator.Attest(CHALLENGE, rpId: "evil.test"),
            CHALLENGE,
            _relyingParty
        );

        Assert.Equal(PasskeyCheckResultCode.RelyingPartyMismatchError, result.ResultCode);
    }

    [Fact]
    public void CheckAttestation_Refuses_WhenTheUserWasNotPresent()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var result = _provider.CheckAttestation(
            authenticator.Attest(CHALLENGE, flags: FakeAuthenticator.USER_VERIFIED),
            CHALLENGE,
            _relyingParty
        );

        Assert.Equal(PasskeyCheckResultCode.UserNotPresentError, result.ResultCode);
    }

    [Fact]
    public void CheckAttestation_Refuses_ACredentialIdTheAuthenticatorDidNotReport()
    {
        using var authenticator = FakeAuthenticator.Es256();
        using var other = FakeAuthenticator.Es256();

        var result = _provider.CheckAttestation(
            authenticator.Attest(CHALLENGE) with
            {
                CredentialId = other.CredentialId,
            },
            CHALLENGE,
            _relyingParty
        );

        Assert.Equal(PasskeyCheckResultCode.CredentialMismatchError, result.ResultCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CheckAttestation_Refuses_APublicKeyOtherThanTheOneTheAuthenticatorReported(
        bool es256
    )
    {
        using var authenticator = es256 ? FakeAuthenticator.Es256() : FakeAuthenticator.Rs256();
        using var other = es256 ? FakeAuthenticator.Es256() : FakeAuthenticator.Rs256();

        var result = _provider.CheckAttestation(
            authenticator.Attest(CHALLENGE) with
            {
                PublicKey = other.PublicKey,
            },
            CHALLENGE,
            _relyingParty
        );

        Assert.Equal(PasskeyCheckResultCode.PublicKeyMismatchError, result.ResultCode);
    }

    [Theory]
    [InlineData(new byte[] { 0xA1, 0x01 })]
    [InlineData(new byte[] { 0x01 })]
    [InlineData(new byte[] { 0xBF, 0x01, 0x02, 0xFF })]
    [InlineData(new byte[] { 0xA2, 0x01, 0x02, 0x01, 0x02 })]
    [InlineData(new byte[] { 0xA1, 0x21, 0x5A, 0xFF, 0xFF, 0xFF, 0xFF })]
    public void CheckAttestation_Refuses_AuthenticatorDataWhoseKeyCannotBeRead(byte[] coseKey)
    {
        using var authenticator = FakeAuthenticator.Es256();
        authenticator.CoseKeyOverride = coseKey;

        var result = _provider.CheckAttestation(
            authenticator.Attest(CHALLENGE),
            CHALLENGE,
            _relyingParty
        );

        Assert.Equal(PasskeyCheckResultCode.InvalidAuthenticatorDataError, result.ResultCode);
    }

    [Fact]
    public void CheckAttestation_Refuses_AnEs256KeyOnACurveOtherThanP256()
    {
        using var authenticator = FakeAuthenticator.Es256On(ECCurve.NamedCurves.brainpoolP256r1);

        var result = _provider.CheckAttestation(
            authenticator.Attest(CHALLENGE),
            CHALLENGE,
            _relyingParty
        );

        Assert.Equal(PasskeyCheckResultCode.UnsupportedAlgorithmError, result.ResultCode);
    }

    [Fact]
    public void CheckAttestation_Refuses_AnUnsupportedAlgorithm()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var result = _provider.CheckAttestation(
            authenticator.Attest(CHALLENGE) with
            {
                Algorithm = -8,
            },
            CHALLENGE,
            _relyingParty
        );

        Assert.Equal(PasskeyCheckResultCode.UnsupportedAlgorithmError, result.ResultCode);
    }

    [Fact]
    public void CheckAttestation_Refuses_AKeyThatDoesNotMatchTheAlgorithm()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var result = _provider.CheckAttestation(
            authenticator.Attest(CHALLENGE) with
            {
                Algorithm = -257,
            },
            CHALLENGE,
            _relyingParty
        );

        Assert.Equal(PasskeyCheckResultCode.UnsupportedAlgorithmError, result.ResultCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CheckAssertion_AcceptsAValidSignature(bool es256)
    {
        using var authenticator = es256 ? FakeAuthenticator.Es256() : FakeAuthenticator.Rs256();
        authenticator.SignCount = 8;

        var result = _provider.CheckAssertion(
            authenticator.Assert(CHALLENGE),
            CHALLENGE,
            _relyingParty,
            Stored(authenticator, 7)
        );

        Assert.True(result.IsValid);
        Assert.Equal(8u, result.SignCount);
    }

    [Fact]
    public void CheckAssertion_AcceptsAZeroCounter_FromAnAuthenticatorThatKeepsNone()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var result = _provider.CheckAssertion(
            authenticator.Assert(CHALLENGE),
            CHALLENGE,
            _relyingParty,
            Stored(authenticator)
        );

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(5u, 5L)]
    [InlineData(4u, 5L)]
    [InlineData(0u, 5L)]
    public void CheckAssertion_Refuses_ACounterThatDidNotMoveForward(uint sent, long stored)
    {
        using var authenticator = FakeAuthenticator.Es256();
        authenticator.SignCount = sent;

        var result = _provider.CheckAssertion(
            authenticator.Assert(CHALLENGE),
            CHALLENGE,
            _relyingParty,
            Stored(authenticator, stored)
        );

        Assert.Equal(PasskeyCheckResultCode.SignCountError, result.ResultCode);
    }

    [Fact]
    public void CheckAssertion_Refuses_ASignatureFromAnotherKey()
    {
        using var authenticator = FakeAuthenticator.Es256();
        using var other = FakeAuthenticator.Es256();

        var stored = Stored(authenticator);
        stored.PublicKey = other.PublicKey;

        var result = _provider.CheckAssertion(
            authenticator.Assert(CHALLENGE),
            CHALLENGE,
            _relyingParty,
            stored
        );

        Assert.Equal(PasskeyCheckResultCode.InvalidSignatureError, result.ResultCode);
    }

    [Fact]
    public void CheckAssertion_Refuses_ATamperedClientData()
    {
        using var authenticator = FakeAuthenticator.Es256();
        var assertion = authenticator.Assert(CHALLENGE);
        var tampered = assertion with
        {
            ClientDataJson = Base64Url.EncodeToString([
                .. Base64Url.DecodeFromChars(assertion.ClientDataJson),
                (byte)' ',
            ]),
        };

        var result = _provider.CheckAssertion(
            tampered,
            CHALLENGE,
            _relyingParty,
            Stored(authenticator)
        );

        Assert.Equal(PasskeyCheckResultCode.InvalidSignatureError, result.ResultCode);
    }

    [Fact]
    public void CheckAssertion_Refuses_TheWrongChallenge()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var result = _provider.CheckAssertion(
            authenticator.Assert("other"),
            CHALLENGE,
            _relyingParty,
            Stored(authenticator)
        );

        Assert.Equal(PasskeyCheckResultCode.InvalidClientDataError, result.ResultCode);
    }

    [Fact]
    public void CheckAssertion_Refuses_AnotherCredential()
    {
        using var authenticator = FakeAuthenticator.Es256();
        using var other = FakeAuthenticator.Es256();

        var result = _provider.CheckAssertion(
            authenticator.Assert(CHALLENGE),
            CHALLENGE,
            _relyingParty,
            Stored(other)
        );

        Assert.Equal(PasskeyCheckResultCode.CredentialMismatchError, result.ResultCode);
    }

    [Fact]
    public void CheckAssertion_Refuses_WhenTheUserWasNotPresent()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var result = _provider.CheckAssertion(
            authenticator.Assert(CHALLENGE, flags: 0),
            CHALLENGE,
            _relyingParty,
            Stored(authenticator)
        );

        Assert.Equal(PasskeyCheckResultCode.UserNotPresentError, result.ResultCode);
    }

    [Fact]
    public void CheckAssertion_ReportsUserVerification()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var result = _provider.CheckAssertion(
            authenticator.Assert(CHALLENGE, flags: FakeAuthenticator.USER_PRESENT),
            CHALLENGE,
            _relyingParty,
            Stored(authenticator)
        );

        Assert.True(result.IsValid);
        Assert.False(result.UserVerified);
    }
}
