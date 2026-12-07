namespace Corely.IAM.Passkeys.Models;

internal enum PasskeyCheckResultCode
{
    Valid,
    InvalidClientDataError,
    InvalidAuthenticatorDataError,
    RelyingPartyMismatchError,
    UserNotPresentError,
    CredentialMismatchError,
    PublicKeyMismatchError,
    UnsupportedAlgorithmError,
    InvalidSignatureError,
    SignCountError,
}

internal record PasskeyCheckResult(
    PasskeyCheckResultCode ResultCode,
    uint SignCount,
    bool UserVerified
)
{
    public bool IsValid => ResultCode == PasskeyCheckResultCode.Valid;

    public static PasskeyCheckResult Failed(PasskeyCheckResultCode resultCode) =>
        new(resultCode, 0, false);
}
