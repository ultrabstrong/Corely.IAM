using Corely.IAM.Models;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.TotpAuths.Models;

namespace Corely.IAM.Security.Models.Extensions;

internal static class ReauthenticationResultCodeExtensions
{
    extension(ReauthenticationResultCode resultCode)
    {
        public RegisterPasswordResultCode ToRegisterPasswordResultCode() =>
            resultCode switch
            {
                ReauthenticationResultCode.Success => RegisterPasswordResultCode.Success,
                ReauthenticationResultCode.SecondFactorRequiredError =>
                    RegisterPasswordResultCode.SecondFactorRequiredError,
                ReauthenticationResultCode.InvalidSecondFactorError =>
                    RegisterPasswordResultCode.InvalidSecondFactorError,
                _ => throw Unmapped(resultCode),
            };

        public ModifyResultCode ToModifyResultCode() =>
            resultCode switch
            {
                ReauthenticationResultCode.Success => ModifyResultCode.Success,
                ReauthenticationResultCode.BasicAuthNotFoundError =>
                    ModifyResultCode.BasicAuthNotFoundError,
                ReauthenticationResultCode.InvalidCurrentPasswordError =>
                    ModifyResultCode.InvalidCurrentPasswordError,
                ReauthenticationResultCode.UserLockedError => ModifyResultCode.UserLockedError,
                ReauthenticationResultCode.SecondFactorRequiredError =>
                    ModifyResultCode.SecondFactorRequiredError,
                ReauthenticationResultCode.InvalidSecondFactorError =>
                    ModifyResultCode.InvalidSecondFactorError,
                ReauthenticationResultCode.FederatedSignInRequiredError =>
                    ModifyResultCode.FederatedSignInRequiredError,
                ReauthenticationResultCode.NoReauthenticationMethodError =>
                    ModifyResultCode.NoReauthenticationMethodError,
                _ => throw Unmapped(resultCode),
            };

        public ModifyPasswordResultCode ToModifyPasswordResultCode() =>
            resultCode switch
            {
                ReauthenticationResultCode.Success => ModifyPasswordResultCode.Success,
                ReauthenticationResultCode.BasicAuthNotFoundError =>
                    ModifyPasswordResultCode.BasicAuthNotFoundError,
                ReauthenticationResultCode.InvalidCurrentPasswordError =>
                    ModifyPasswordResultCode.InvalidCurrentPasswordError,
                ReauthenticationResultCode.UserLockedError =>
                    ModifyPasswordResultCode.UserLockedError,
                ReauthenticationResultCode.SecondFactorRequiredError =>
                    ModifyPasswordResultCode.SecondFactorRequiredError,
                ReauthenticationResultCode.InvalidSecondFactorError =>
                    ModifyPasswordResultCode.InvalidSecondFactorError,
                _ => throw Unmapped(resultCode),
            };

        public DeregisterBasicAuthResultCode ToDeregisterBasicAuthResultCode() =>
            resultCode switch
            {
                ReauthenticationResultCode.Success => DeregisterBasicAuthResultCode.Success,
                ReauthenticationResultCode.BasicAuthNotFoundError =>
                    DeregisterBasicAuthResultCode.NotFoundError,
                ReauthenticationResultCode.InvalidCurrentPasswordError =>
                    DeregisterBasicAuthResultCode.InvalidCurrentPasswordError,
                ReauthenticationResultCode.UserLockedError =>
                    DeregisterBasicAuthResultCode.UserLockedError,
                ReauthenticationResultCode.SecondFactorRequiredError =>
                    DeregisterBasicAuthResultCode.SecondFactorRequiredError,
                ReauthenticationResultCode.InvalidSecondFactorError =>
                    DeregisterBasicAuthResultCode.InvalidSecondFactorError,
                _ => throw Unmapped(resultCode),
            };

        public CompromiseAccountKeyResultCode ToCompromiseAccountKeyResultCode() =>
            resultCode switch
            {
                ReauthenticationResultCode.Success => CompromiseAccountKeyResultCode.Success,
                ReauthenticationResultCode.BasicAuthNotFoundError =>
                    CompromiseAccountKeyResultCode.BasicAuthNotFoundError,
                ReauthenticationResultCode.InvalidCurrentPasswordError =>
                    CompromiseAccountKeyResultCode.InvalidCurrentPasswordError,
                ReauthenticationResultCode.UserLockedError =>
                    CompromiseAccountKeyResultCode.UserLockedError,
                ReauthenticationResultCode.SecondFactorRequiredError =>
                    CompromiseAccountKeyResultCode.SecondFactorRequiredError,
                ReauthenticationResultCode.InvalidSecondFactorError =>
                    CompromiseAccountKeyResultCode.InvalidSecondFactorError,
                ReauthenticationResultCode.FederatedSignInRequiredError =>
                    CompromiseAccountKeyResultCode.FederatedSignInRequiredError,
                ReauthenticationResultCode.NoReauthenticationMethodError =>
                    CompromiseAccountKeyResultCode.NoReauthenticationMethodError,
                _ => throw Unmapped(resultCode),
            };

        public RevealAccountKeyResultCode ToRevealAccountKeyResultCode() =>
            resultCode switch
            {
                ReauthenticationResultCode.Success => RevealAccountKeyResultCode.Success,
                ReauthenticationResultCode.BasicAuthNotFoundError =>
                    RevealAccountKeyResultCode.BasicAuthNotFoundError,
                ReauthenticationResultCode.InvalidCurrentPasswordError =>
                    RevealAccountKeyResultCode.InvalidCurrentPasswordError,
                ReauthenticationResultCode.UserLockedError =>
                    RevealAccountKeyResultCode.UserLockedError,
                ReauthenticationResultCode.SecondFactorRequiredError =>
                    RevealAccountKeyResultCode.SecondFactorRequiredError,
                ReauthenticationResultCode.InvalidSecondFactorError =>
                    RevealAccountKeyResultCode.InvalidSecondFactorError,
                ReauthenticationResultCode.FederatedSignInRequiredError =>
                    RevealAccountKeyResultCode.FederatedSignInRequiredError,
                ReauthenticationResultCode.NoReauthenticationMethodError =>
                    RevealAccountKeyResultCode.NoReauthenticationMethodError,
                _ => throw Unmapped(resultCode),
            };

        public DeregisterPasskeyResultCode ToDeregisterPasskeyResultCode() =>
            resultCode switch
            {
                ReauthenticationResultCode.Success => DeregisterPasskeyResultCode.Success,
                ReauthenticationResultCode.SecondFactorRequiredError =>
                    DeregisterPasskeyResultCode.SecondFactorRequiredError,
                ReauthenticationResultCode.InvalidSecondFactorError =>
                    DeregisterPasskeyResultCode.InvalidSecondFactorError,
                _ => throw Unmapped(resultCode),
            };

        public StartPasskeyRegistrationResultCode ToStartPasskeyRegistrationResultCode() =>
            resultCode switch
            {
                ReauthenticationResultCode.Success => StartPasskeyRegistrationResultCode.Success,
                ReauthenticationResultCode.SecondFactorRequiredError =>
                    StartPasskeyRegistrationResultCode.SecondFactorRequiredError,
                ReauthenticationResultCode.InvalidSecondFactorError =>
                    StartPasskeyRegistrationResultCode.InvalidSecondFactorError,
                _ => throw Unmapped(resultCode),
            };

        public EnableTotpResultCode ToEnableTotpResultCode() =>
            resultCode switch
            {
                ReauthenticationResultCode.Success => EnableTotpResultCode.Success,
                ReauthenticationResultCode.SecondFactorRequiredError =>
                    EnableTotpResultCode.SecondFactorRequiredError,
                ReauthenticationResultCode.InvalidSecondFactorError =>
                    EnableTotpResultCode.InvalidSecondFactorError,
                _ => throw Unmapped(resultCode),
            };

        public RegenerateRecoveryCodesResultCode ToRegenerateRecoveryCodesResultCode() =>
            resultCode switch
            {
                ReauthenticationResultCode.Success => RegenerateRecoveryCodesResultCode.Success,
                ReauthenticationResultCode.SecondFactorRequiredError =>
                    RegenerateRecoveryCodesResultCode.SecondFactorRequiredError,
                ReauthenticationResultCode.InvalidSecondFactorError =>
                    RegenerateRecoveryCodesResultCode.InvalidSecondFactorError,
                _ => throw Unmapped(resultCode),
            };
    }

    private static ArgumentOutOfRangeException Unmapped(ReauthenticationResultCode resultCode) =>
        new(
            nameof(resultCode),
            resultCode,
            $"Unmapped {nameof(ReauthenticationResultCode)}: {resultCode}"
        );
}
