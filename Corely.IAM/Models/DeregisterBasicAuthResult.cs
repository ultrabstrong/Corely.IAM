namespace Corely.IAM.Models;

public enum DeregisterBasicAuthResultCode
{
    Success,
    NotFoundError,
    LastAuthMethodError,
    InvalidCurrentPasswordError,
    UserLockedError,
    SecondFactorRequiredError,
    InvalidSecondFactorError,
    UnauthorizedError,
}

public record DeregisterBasicAuthResult(DeregisterBasicAuthResultCode ResultCode, string Message);
