using Corely.IAM.Users.Models;

namespace Corely.IAM.OAuthAuthorizationCodes.Models.Extensions;

internal static class UserAuthTokenResultCodeExtensions
{
    extension(UserAuthTokenResultCode code)
    {
        public RedeemOAuthAuthorizationCodeResultCode ToRedeemOAuthAuthorizationCodeResultCode() =>
            code switch
            {
                UserAuthTokenResultCode.Success => RedeemOAuthAuthorizationCodeResultCode.Success,
                UserAuthTokenResultCode.UserNotFoundError
                or UserAuthTokenResultCode.SignatureKeyNotFoundError =>
                    RedeemOAuthAuthorizationCodeResultCode.UserNotFoundError,
                _ => RedeemOAuthAuthorizationCodeResultCode.AccountAccessError,
            };
    }
}
