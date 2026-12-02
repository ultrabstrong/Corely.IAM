using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Web.Endpoints;
using Corely.IAM.Web.Extensions;

namespace Corely.IAM.Web.UnitTests.Extensions;

public class RedeemOAuthAuthorizationCodeResultCodeExtensionsTests
{
    [Fact]
    public void TokenError_IsInvalidRequest_ForAMalformedRequest() =>
        Assert.Equal(
            TokenErrorResponse.INVALID_REQUEST,
            RedeemOAuthAuthorizationCodeResultCode.ValidationError.TokenError()
        );

    [Fact]
    public void TokenError_IsInvalidGrant_ForEveryRefusalOfTheCode()
    {
        foreach (
            var code in Enum.GetValues<RedeemOAuthAuthorizationCodeResultCode>()
                .Where(c =>
                    c
                        is not RedeemOAuthAuthorizationCodeResultCode.Success
                            and not RedeemOAuthAuthorizationCodeResultCode.ValidationError
                )
        )
            Assert.Equal(TokenErrorResponse.INVALID_GRANT, code.TokenError());
    }
}
