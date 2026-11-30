namespace Corely.IAM.Models;

public enum RegisterPasskeyResultCode
{
    Success,
    PasskeysNotConfiguredError,
    ChallengeNotFoundError,
    InvalidAttestationError,
    CredentialExistsError,
    ValidationError,
    UnauthorizedError,
}

public record RegisterPasskeyResult(
    RegisterPasskeyResultCode ResultCode,
    string Message,
    Guid PasskeyId,
    string[]? RecoveryCodes
);
