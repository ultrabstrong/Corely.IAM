using Corely.IAM.Models;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Processors;
using Corely.IAM.Platform.Providers;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.RecoveryCodes.Processors;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Models.Extensions;
using Corely.IAM.Security.Providers;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.TotpAuths.Processors;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Providers;
using Corely.IAM.Validators;

namespace Corely.IAM.Services;

internal class MfaService(
    ITotpAuthProcessor totpAuthProcessor,
    IPasskeyProcessor passkeyProcessor,
    IRecoveryCodeProcessor recoveryCodeProcessor,
    ISecondFactorProvider secondFactorProvider,
    ISecurityPolicyProvider securityPolicyProvider,
    IUserContextProvider userContextProvider,
    IValidationProvider validationProvider,
    IAuthenticationProvider authenticationProvider,
    IReauthenticationProvider reauthenticationProvider
) : IMfaService
{
    private const string TOTP_ISSUER = "Corely.IAM";

    public async Task<EnableTotpResult> EnableTotpAsync(EnableTotpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var context = userContextProvider.GetUserContext()!;
        var userId = context.User!.Id;

        var proof = await reauthenticationProvider.VerifySecondFactorAsync(
            userId,
            request.SecondFactor
        );
        if (proof.ResultCode != ReauthenticationResultCode.Success)
        {
            return new EnableTotpResult(
                proof.ResultCode.ToEnableTotpResultCode(),
                proof.Message,
                null,
                null,
                null
            );
        }

        var before = await secondFactorProvider.GetSecondFactorsAsync(userId);
        var result = await totpAuthProcessor.EnableTotpAsync(
            userId,
            TOTP_ISSUER,
            context.User.Email
        );
        if (result.ResultCode != EnableTotpResultCode.Success)
            return result;

        return result with
        {
            RecoveryCodes = await secondFactorProvider.IssueRecoveryCodesIfFirstAsync(
                userId,
                before
            ),
        };
    }

    public async Task<ConfirmTotpResult> ConfirmTotpAsync(ConfirmTotpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var validation = validationProvider.ValidateAndLog(request);
        if (!validation.IsValid)
        {
            return new ConfirmTotpResult(
                ConfirmTotpResultCode.InvalidCodeError,
                validation.Message
            );
        }

        var context = userContextProvider.GetUserContext()!;

        var result = await totpAuthProcessor.ConfirmTotpAsync(context.User!.Id, request.Code);
        if (result.ResultCode == ConfirmTotpResultCode.Success)
            await authenticationProvider.RevokeAllUserAuthTokensAsync(
                context.User.Id,
                context.AuthTokenId
            );
        return result;
    }

    public async Task<DisableTotpResult> DisableTotpAsync(DisableTotpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var validation = validationProvider.ValidateAndLog(request);
        if (!validation.IsValid)
        {
            return new DisableTotpResult(
                DisableTotpResultCode.InvalidCodeError,
                validation.Message
            );
        }

        var context = userContextProvider.GetUserContext()!;

        var result = await totpAuthProcessor.DisableTotpAsync(context.User!.Id, request.Code);
        if (result.ResultCode == DisableTotpResultCode.Success)
        {
            await secondFactorProvider.SettleAfterRemovalAsync(context.User.Id);
            await authenticationProvider.RevokeAllUserAuthTokensAsync(
                context.User.Id,
                context.AuthTokenId
            );
        }
        return result;
    }

    public async Task<RegenerateRecoveryCodesResult> RegenerateRecoveryCodesAsync(
        RegenerateRecoveryCodesRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var context = userContextProvider.GetUserContext()!;
        var userId = context.User!.Id;

        if (!(await secondFactorProvider.GetSecondFactorsAsync(userId)).Any)
        {
            return new RegenerateRecoveryCodesResult(
                RegenerateRecoveryCodesResultCode.NoSecondFactorError,
                "Recovery codes back up a second factor, and none is turned on",
                null
            );
        }

        var proof = await reauthenticationProvider.VerifySecondFactorAsync(
            userId,
            request.SecondFactor
        );
        if (proof.ResultCode != ReauthenticationResultCode.Success)
        {
            return new RegenerateRecoveryCodesResult(
                proof.ResultCode.ToRegenerateRecoveryCodesResultCode(),
                proof.Message,
                null
            );
        }

        var codes = await recoveryCodeProcessor.IssueRecoveryCodesAsync(userId);
        await authenticationProvider.RevokeAllUserAuthTokensAsync(userId, context.AuthTokenId);
        return new RegenerateRecoveryCodesResult(
            RegenerateRecoveryCodesResultCode.Success,
            string.Empty,
            codes
        );
    }

    public async Task<SecondFactorStatusResult> GetSecondFactorStatusAsync()
    {
        var userId = userContextProvider.GetUserContext()!.User!.Id;

        var factors = await secondFactorProvider.GetSecondFactorsAsync(userId);
        return new SecondFactorStatusResult(
            SecondFactorStatusResultCode.Success,
            string.Empty,
            factors.Totp,
            await passkeyProcessor.CountPasskeysAsync(userId),
            factors.Preferred,
            await recoveryCodeProcessor.CountRemainingRecoveryCodesAsync(userId),
            (await securityPolicyProvider.GetPolicyAsync()).AllowsPasskeys
        );
    }

    public async Task<ModifyResult> ModifyPreferredSecondFactorAsync(
        UpdatePreferredSecondFactorRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var userId = userContextProvider.GetUserContext()!.User!.Id;

        var factors = await secondFactorProvider.GetSecondFactorsAsync(userId);
        if (!factors.HasBoth)
        {
            return new ModifyResult(
                ModifyResultCode.ValidationError,
                "A preferred second factor needs both an authenticator app and a passkey"
            );
        }

        await secondFactorProvider.SetPreferredSecondFactorAsync(
            userId,
            request.PreferredSecondFactor
        );
        return new ModifyResult(ModifyResultCode.Success, string.Empty);
    }

    public async Task<StartPasskeyVerificationResult> StartPasskeyReauthenticationAsync() =>
        await passkeyProcessor.StartPasskeyVerificationAsync(
            userContextProvider.GetUserContext()!.User!.Id,
            PasskeyChallengePurpose.Reauthenticate,
            null
        );
}
