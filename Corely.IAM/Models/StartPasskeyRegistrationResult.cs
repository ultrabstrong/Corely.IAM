namespace Corely.IAM.Models;

public enum StartPasskeyRegistrationResultCode
{
    Success,
    PasskeysNotConfiguredError,
    UserNotFoundError,
    SecondFactorRequiredError,
    InvalidSecondFactorError,
    UnauthorizedError,
}

public record StartPasskeyRegistrationResult(
    StartPasskeyRegistrationResultCode ResultCode,
    string Message,
    string? OptionsJson
);
