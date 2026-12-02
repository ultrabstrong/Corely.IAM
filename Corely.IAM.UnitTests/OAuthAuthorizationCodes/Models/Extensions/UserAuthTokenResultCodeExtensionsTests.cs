using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models.Extensions;
using Corely.IAM.Users.Models;

namespace Corely.IAM.UnitTests.OAuthAuthorizationCodes.Models.Extensions;

public class UserAuthTokenResultCodeExtensionsTests
{
    [Theory]
    [InlineData(UserAuthTokenResultCode.Success, RedeemOAuthAuthorizationCodeResultCode.Success)]
    [InlineData(
        UserAuthTokenResultCode.UserNotFoundError,
        RedeemOAuthAuthorizationCodeResultCode.UserNotFoundError
    )]
    [InlineData(
        UserAuthTokenResultCode.SignatureKeyNotFoundError,
        RedeemOAuthAuthorizationCodeResultCode.UserNotFoundError
    )]
    [InlineData(
        UserAuthTokenResultCode.AccountNotFoundError,
        RedeemOAuthAuthorizationCodeResultCode.AccountAccessError
    )]
    [InlineData(
        UserAuthTokenResultCode.TwoFactorRequiredError,
        RedeemOAuthAuthorizationCodeResultCode.AccountAccessError
    )]
    [InlineData(
        UserAuthTokenResultCode.SessionNotFoundError,
        RedeemOAuthAuthorizationCodeResultCode.AccountAccessError
    )]
    public void ToRedeemOAuthAuthorizationCodeResultCode_MapsEveryCode(
        Enum code,
        RedeemOAuthAuthorizationCodeResultCode expected
    ) =>
        Assert.Equal(
            expected,
            ((UserAuthTokenResultCode)code).ToRedeemOAuthAuthorizationCodeResultCode()
        );

    [Fact]
    public void EveryCode_IsMapped()
    {
        foreach (var code in Enum.GetValues<UserAuthTokenResultCode>())
            Assert.True(Enum.IsDefined(code.ToRedeemOAuthAuthorizationCodeResultCode()));
    }
}
