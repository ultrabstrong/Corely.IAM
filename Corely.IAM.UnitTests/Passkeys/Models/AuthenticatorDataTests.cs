using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Models.Extensions;

namespace Corely.IAM.UnitTests.Passkeys.Models;

public class AuthenticatorDataTests
{
    [Fact]
    public void Parse_ReadsTheFlagsCounterAndCredentialId()
    {
        using var authenticator = FakeAuthenticator.Es256();
        authenticator.SignCount = 42;

        var data = AuthenticatorData.Parse(
            authenticator.AuthenticatorData(
                FakeAuthenticator.RP_ID,
                FakeAuthenticator.USER_PRESENT,
                true
            )
        )!;

        Assert.True(data.UserPresent);
        Assert.False(data.UserVerified);
        Assert.Equal(42u, data.SignCount);
        Assert.Equal(authenticator.CredentialIdBytes, data.CredentialId);
        Assert.True(data.IsFor(new PasskeyRelyingParty(FakeAuthenticator.RP_ID, "Example")));
        Assert.False(data.IsFor(new PasskeyRelyingParty("other.com", "Other")));
    }

    [Fact]
    public void Parse_LeavesOutTheCredentialId_WhenTheFlagIsOff()
    {
        using var authenticator = FakeAuthenticator.Es256();

        var data = AuthenticatorData.Parse(
            authenticator.AuthenticatorData(
                FakeAuthenticator.RP_ID,
                FakeAuthenticator.USER_PRESENT | FakeAuthenticator.USER_VERIFIED,
                false
            )
        )!;

        Assert.True(data.UserVerified);
        Assert.Null(data.CredentialId);
    }

    [Fact]
    public void Parse_ReturnsNull_WhenTooShort() =>
        Assert.Null(AuthenticatorData.Parse(new byte[36]));

    [Fact]
    public void Parse_ReturnsNull_WhenTheCredentialIdIsCutShort()
    {
        using var authenticator = FakeAuthenticator.Es256();
        var bytes = authenticator.AuthenticatorData(FakeAuthenticator.RP_ID, 0x01, true);

        Assert.Null(AuthenticatorData.Parse(bytes[..^4]));
    }

    [Fact]
    public void Parse_ReturnsNull_ForTextThatIsNotBase64Url() =>
        Assert.Null(AuthenticatorData.Parse("not base64url!"));

    [Fact]
    public void Failure_IsNull_ForThisDomainWithTheUserPresent()
    {
        using var authenticator = FakeAuthenticator.Es256();

        Assert.Null(Data(authenticator, FakeAuthenticator.USER_PRESENT).Failure(RelyingParty));
    }

    [Fact]
    public void Failure_IsARelyingPartyMismatch_ForAnotherDomain()
    {
        using var authenticator = FakeAuthenticator.Es256();

        Assert.Equal(
            PasskeyCheckResultCode.RelyingPartyMismatchError,
            Data(authenticator, FakeAuthenticator.USER_PRESENT, "other.com").Failure(RelyingParty)
        );
    }

    [Fact]
    public void Failure_IsUserNotPresent_WhenTheFlagIsOff()
    {
        using var authenticator = FakeAuthenticator.Es256();

        Assert.Equal(
            PasskeyCheckResultCode.UserNotPresentError,
            Data(authenticator, FakeAuthenticator.USER_VERIFIED).Failure(RelyingParty)
        );
    }

    [Theory]
    [InlineData((byte)0x10, true)]
    [InlineData((byte)0x08, false)]
    [InlineData((byte)0x18, false)]
    public void Failure_RefusesABackedUpCredential_ThatIsNotEligibleForBackup(
        byte backup,
        bool refused
    )
    {
        using var authenticator = FakeAuthenticator.Es256();
        authenticator.Backup = backup;

        Assert.Equal(
            refused ? PasskeyCheckResultCode.InvalidAuthenticatorDataError : null,
            Data(authenticator, FakeAuthenticator.USER_PRESENT).Failure(RelyingParty)
        );
    }

    [Fact]
    public void SignedBytes_AreTheDataThenTheClientDataHash()
    {
        using var authenticator = FakeAuthenticator.Es256();
        var data = Data(authenticator, FakeAuthenticator.USER_PRESENT);
        var clientData = ClientData.Parse(
            FakeAuthenticator.ClientDataJson(
                ClientData.GET_TYPE,
                "challenge",
                FakeAuthenticator.ORIGIN
            )
        )!;

        Assert.Equal(
            [.. data.Bytes, .. SHA256.HashData(clientData.Bytes)],
            data.SignedBytes(clientData)
        );
    }

    [Theory]
    [InlineData(0u, 0L, true)]
    [InlineData(5u, 4L, true)]
    [InlineData(1u, 0L, true)]
    [InlineData(5u, 5L, false)]
    [InlineData(4u, 5L, false)]
    [InlineData(0u, 5L, false)]
    public void AdvancesSignCount_AllowsZeroBothSides_OrAHigherCount(
        uint signCount,
        long stored,
        bool expected
    )
    {
        using var authenticator = FakeAuthenticator.Es256();
        authenticator.SignCount = signCount;

        Assert.Equal(
            expected,
            Data(authenticator, FakeAuthenticator.USER_PRESENT).AdvancesSignCount(stored)
        );
    }

    private static readonly PasskeyRelyingParty RelyingParty = new(
        FakeAuthenticator.RP_ID,
        "Example"
    );

    private static AuthenticatorData Data(
        FakeAuthenticator authenticator,
        byte flags,
        string rpId = FakeAuthenticator.RP_ID
    ) => AuthenticatorData.Parse(authenticator.AuthenticatorData(rpId, flags, false))!;
}
