namespace Corely.IAM.Models;

public enum DeregisterPasskeyResultCode
{
    Success,
    NotFoundError,
    SecondFactorRequiredError,
    InvalidSecondFactorError,
    UnauthorizedError,
}

public record DeregisterPasskeyResult(DeregisterPasskeyResultCode ResultCode, string Message);
