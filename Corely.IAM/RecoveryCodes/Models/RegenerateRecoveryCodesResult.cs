namespace Corely.IAM.RecoveryCodes.Models;

public enum RegenerateRecoveryCodesResultCode
{
    Success,
    NoSecondFactorError,
    SecondFactorRequiredError,
    InvalidSecondFactorError,
    UnauthorizedError,
}

public record RegenerateRecoveryCodesResult(
    RegenerateRecoveryCodesResultCode ResultCode,
    string Message,
    string[]? RecoveryCodes
);
