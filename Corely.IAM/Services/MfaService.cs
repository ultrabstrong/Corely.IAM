using Corely.Common.Extensions;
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

    private readonly ITotpAuthProcessor _totpAuthProcessor = totpAuthProcessor.ThrowIfNull(
        nameof(totpAuthProcessor)
    );
    private readonly IPasskeyProcessor _passkeyProcessor = passkeyProcessor.ThrowIfNull(
        nameof(passkeyProcessor)
    );
    private readonly IRecoveryCodeProcessor _recoveryCodeProcessor =
        recoveryCodeProcessor.ThrowIfNull(nameof(recoveryCodeProcessor));
    private readonly ISecondFactorProvider _secondFactorProvider = secondFactorProvider.ThrowIfNull(
        nameof(secondFactorProvider)
    );
    private readonly ISecurityPolicyProvider _securityPolicyProvider =
        securityPolicyProvider.ThrowIfNull(nameof(securityPolicyProvider));
    private readonly IUserContextProvider _userContextProvider = userContextProvider.ThrowIfNull(
        nameof(userContextProvider)
    );
    private readonly IValidationProvider _validationProvider = validationProvider.ThrowIfNull(
        nameof(validationProvider)
    );
    private readonly IAuthenticationProvider _authenticationProvider =
        authenticationProvider.ThrowIfNull(nameof(authenticationProvider));
    private readonly IReauthenticationProvider _reauthenticationProvider =
        reauthenticationProvider.ThrowIfNull(nameof(reauthenticationProvider));

    public async Task<EnableTotpResult> EnableTotpAsync(EnableTotpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var context = _userContextProvider.GetUserContext()!;
        var userId = context.User!.Id;

        var proof = await _reauthenticationProvider.VerifySecondFactorAsync(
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

        var before = await _secondFactorProvider.GetSecondFactorsAsync(userId);
        var result = await _totpAuthProcessor.EnableTotpAsync(
            userId,
            TOTP_ISSUER,
            context.User.Email
        );
        if (result.ResultCode != EnableTotpResultCode.Success)
            return result;

        return result with
        {
            RecoveryCodes = await _secondFactorProvider.IssueRecoveryCodesIfFirstAsync(
                userId,
                before
            ),
        };
    }

    public async Task<ConfirmTotpResult> ConfirmTotpAsync(ConfirmTotpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var validation = _validationProvider.ValidateAndLog(request);
        if (!validation.IsValid)
        {
            return new ConfirmTotpResult(
                ConfirmTotpResultCode.InvalidCodeError,
                validation.Message
            );
        }

        var context = _userContextProvider.GetUserContext()!;

        var result = await _totpAuthProcessor.ConfirmTotpAsync(context.User!.Id, request.Code);
        if (result.ResultCode == ConfirmTotpResultCode.Success)
            await _authenticationProvider.RevokeAllUserAuthTokensAsync(
                context.User.Id,
                context.AuthTokenId
            );
        return result;
    }

    public async Task<DisableTotpResult> DisableTotpAsync(DisableTotpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var validation = _validationProvider.ValidateAndLog(request);
        if (!validation.IsValid)
        {
            return new DisableTotpResult(
                DisableTotpResultCode.InvalidCodeError,
                validation.Message
            );
        }

        var context = _userContextProvider.GetUserContext()!;

        var result = await _totpAuthProcessor.DisableTotpAsync(context.User!.Id, request.Code);
        if (result.ResultCode == DisableTotpResultCode.Success)
        {
            await _secondFactorProvider.SettleAfterRemovalAsync(context.User.Id);
            await _authenticationProvider.RevokeAllUserAuthTokensAsync(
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
        var context = _userContextProvider.GetUserContext()!;
        var userId = context.User!.Id;

        if (!(await _secondFactorProvider.GetSecondFactorsAsync(userId)).Any)
        {
            return new RegenerateRecoveryCodesResult(
                RegenerateRecoveryCodesResultCode.NoSecondFactorError,
                "Recovery codes back up a second factor, and none is turned on",
                null
            );
        }

        var proof = await _reauthenticationProvider.VerifySecondFactorAsync(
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

        var codes = await _recoveryCodeProcessor.IssueRecoveryCodesAsync(userId);
        await _authenticationProvider.RevokeAllUserAuthTokensAsync(userId, context.AuthTokenId);
        return new RegenerateRecoveryCodesResult(
            RegenerateRecoveryCodesResultCode.Success,
            string.Empty,
            codes
        );
    }

    public async Task<SecondFactorStatusResult> GetSecondFactorStatusAsync()
    {
        var userId = _userContextProvider.GetUserContext()!.User!.Id;

        var factors = await _secondFactorProvider.GetSecondFactorsAsync(userId);
        return new SecondFactorStatusResult(
            SecondFactorStatusResultCode.Success,
            string.Empty,
            factors.Totp,
            await _passkeyProcessor.CountPasskeysAsync(userId),
            factors.Preferred,
            await _recoveryCodeProcessor.CountRemainingRecoveryCodesAsync(userId),
            (await _securityPolicyProvider.GetPolicyAsync()).AllowsPasskeys
        );
    }

    public async Task<ModifyResult> ModifyPreferredSecondFactorAsync(
        UpdatePreferredSecondFactorRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var userId = _userContextProvider.GetUserContext()!.User!.Id;

        var factors = await _secondFactorProvider.GetSecondFactorsAsync(userId);
        if (!factors.HasBoth)
        {
            return new ModifyResult(
                ModifyResultCode.ValidationError,
                "A preferred second factor needs both an authenticator app and a passkey"
            );
        }

        await _secondFactorProvider.SetPreferredSecondFactorAsync(
            userId,
            request.PreferredSecondFactor
        );
        return new ModifyResult(ModifyResultCode.Success, string.Empty);
    }

    public async Task<StartPasskeyVerificationResult> StartPasskeyReauthenticationAsync() =>
        await _passkeyProcessor.StartPasskeyVerificationAsync(
            _userContextProvider.GetUserContext()!.User!.Id,
            PasskeyChallengePurpose.Reauthenticate,
            null
        );
}
