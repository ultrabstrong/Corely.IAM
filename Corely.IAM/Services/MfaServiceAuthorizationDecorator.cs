using Corely.IAM.Models;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

internal class MfaServiceAuthorizationDecorator(
    IMfaService inner,
    IAuthorizationProvider authorizationProvider
) : IMfaService
{
    private const string UNAUTHORIZED = "Unauthorized";

    public async Task<EnableTotpResult> EnableTotpAsync(EnableTotpRequest request) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.EnableTotpAsync(request)
            : new EnableTotpResult(
                EnableTotpResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null,
                null,
                null
            );

    public async Task<ConfirmTotpResult> ConfirmTotpAsync(ConfirmTotpRequest request) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.ConfirmTotpAsync(request)
            : new ConfirmTotpResult(ConfirmTotpResultCode.UnauthorizedError, UNAUTHORIZED);

    public async Task<DisableTotpResult> DisableTotpAsync(DisableTotpRequest request) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.DisableTotpAsync(request)
            : new DisableTotpResult(DisableTotpResultCode.UnauthorizedError, UNAUTHORIZED);

    public async Task<RegenerateRecoveryCodesResult> RegenerateRecoveryCodesAsync(
        RegenerateRecoveryCodesRequest request
    ) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.RegenerateRecoveryCodesAsync(request)
            : new RegenerateRecoveryCodesResult(
                RegenerateRecoveryCodesResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null
            );

    public async Task<SecondFactorStatusResult> GetSecondFactorStatusAsync() =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.GetSecondFactorStatusAsync()
            : new SecondFactorStatusResult(
                SecondFactorStatusResultCode.UnauthorizedError,
                UNAUTHORIZED,
                false,
                0,
                null,
                0,
                false
            );

    public async Task<ModifyResult> ModifyPreferredSecondFactorAsync(
        UpdatePreferredSecondFactorRequest request
    ) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.ModifyPreferredSecondFactorAsync(request)
            : new ModifyResult(ModifyResultCode.UnauthorizedError, UNAUTHORIZED);

    public async Task<StartPasskeyVerificationResult> StartPasskeyReauthenticationAsync() =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.StartPasskeyReauthenticationAsync()
            : new StartPasskeyVerificationResult(
                StartPasskeyVerificationResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null
            );
}
