namespace Corely.IAM.Models;

public enum RegisterPasswordResultCode
{
    Success,
    BasicAuthExistsError,
    SecondFactorRequiredError,
    InvalidSecondFactorError,
    PasswordValidationError,
    ValidationError,
    UnauthorizedError,
}

public record RegisterPasswordResult(RegisterPasswordResultCode ResultCode, string Message);
