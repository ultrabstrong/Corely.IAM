namespace Corely.IAM.Models;

public enum ModifyPasswordResultCode
{
    Success,
    BasicAuthNotFoundError,
    InvalidCurrentPasswordError,
    UserLockedError,
    SecondFactorRequiredError,
    InvalidSecondFactorError,
    PasswordValidationError,
    ValidationError,
    UnauthorizedError,
}

public record ModifyPasswordResult(ModifyPasswordResultCode ResultCode, string Message);
