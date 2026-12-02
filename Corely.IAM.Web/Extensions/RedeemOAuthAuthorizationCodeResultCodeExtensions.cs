using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Web.Endpoints;

namespace Corely.IAM.Web.Extensions;

internal static class RedeemOAuthAuthorizationCodeResultCodeExtensions
{
    extension(RedeemOAuthAuthorizationCodeResultCode code)
    {
        public string TokenError() =>
            code == RedeemOAuthAuthorizationCodeResultCode.ValidationError
                ? TokenErrorResponse.INVALID_REQUEST
                : TokenErrorResponse.INVALID_GRANT;
    }
}
