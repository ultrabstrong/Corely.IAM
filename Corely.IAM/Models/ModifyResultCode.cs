namespace Corely.IAM.Models;

public enum ModifyResultCode
{
    Success,
    NotFoundError,
    UnauthorizedError,
    SystemDefinedError,
    ValidationError,
    UsernameExistsError,
    EmailExistsError,
    BasicAuthNotFoundError,
    InvalidCurrentPasswordError,
    UserLockedError,
    SecondFactorRequiredError,
    InvalidSecondFactorError,
    FederatedSignInRequiredError,
    NoReauthenticationMethodError,
    ResendCooldownError,
    EmailNotSentError,
    EmailConfirmationPending,
}
