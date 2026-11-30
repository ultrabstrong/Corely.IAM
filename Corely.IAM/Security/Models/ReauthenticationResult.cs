namespace Corely.IAM.Security.Models;

internal enum ReauthenticationResultCode
{
    Success,
    BasicAuthNotFoundError,
    InvalidCurrentPasswordError,
    UserLockedError,
    SecondFactorRequiredError,
    InvalidSecondFactorError,
    FederatedSignInRequiredError,
    NoReauthenticationMethodError,
}

internal record ReauthenticationResult(ReauthenticationResultCode ResultCode, string Message)
{
    public static ReauthenticationResult Succeeded { get; } =
        new(ReauthenticationResultCode.Success, string.Empty);
}
