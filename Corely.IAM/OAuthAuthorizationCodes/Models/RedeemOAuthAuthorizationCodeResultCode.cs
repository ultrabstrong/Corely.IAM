namespace Corely.IAM.OAuthAuthorizationCodes.Models;

public enum RedeemOAuthAuthorizationCodeResultCode
{
    Success,
    ValidationError,
    InvalidCodeError,
    CodeExpiredError,
    CodeAlreadyRedeemedError,
    ClientMismatchError,
    RedirectUriMismatchError,
    VerifierMismatchError,
    UserNotFoundError,
    AccountAccessError,
}
