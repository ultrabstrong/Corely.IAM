namespace Corely.IAM.Models;

public enum StartPasskeyVerificationResultCode
{
    Success,
    PasskeysNotConfiguredError,
    NoPasskeysError,
    MfaChallengeExpiredError,
    UnauthorizedError,
}

public record StartPasskeyVerificationResult(
    StartPasskeyVerificationResultCode ResultCode,
    string Message,
    string? OptionsJson
);
