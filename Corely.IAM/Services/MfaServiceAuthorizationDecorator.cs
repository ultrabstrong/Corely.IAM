using Corely.Common.Extensions;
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

    private readonly IMfaService _inner = inner.ThrowIfNull(nameof(inner));
    private readonly IAuthorizationProvider _authorizationProvider =
        authorizationProvider.ThrowIfNull(nameof(authorizationProvider));

    public async Task<EnableTotpResult> EnableTotpAsync(EnableTotpRequest request) =>
        _authorizationProvider.IsNonSystemUserContext()
            ? await _inner.EnableTotpAsync(request)
            : new EnableTotpResult(
                EnableTotpResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null,
                null,
                null
            );

    public async Task<ConfirmTotpResult> ConfirmTotpAsync(ConfirmTotpRequest request) =>
        _authorizationProvider.IsNonSystemUserContext()
            ? await _inner.ConfirmTotpAsync(request)
            : new ConfirmTotpResult(ConfirmTotpResultCode.UnauthorizedError, UNAUTHORIZED);

    public async Task<DisableTotpResult> DisableTotpAsync(DisableTotpRequest request) =>
        _authorizationProvider.IsNonSystemUserContext()
            ? await _inner.DisableTotpAsync(request)
            : new DisableTotpResult(DisableTotpResultCode.UnauthorizedError, UNAUTHORIZED);

    public async Task<RegenerateRecoveryCodesResult> RegenerateRecoveryCodesAsync(
        RegenerateRecoveryCodesRequest request
    ) =>
        _authorizationProvider.IsNonSystemUserContext()
            ? await _inner.RegenerateRecoveryCodesAsync(request)
            : new RegenerateRecoveryCodesResult(
                RegenerateRecoveryCodesResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null
            );

    public async Task<SecondFactorStatusResult> GetSecondFactorStatusAsync() =>
        _authorizationProvider.IsNonSystemUserContext()
            ? await _inner.GetSecondFactorStatusAsync()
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
        _authorizationProvider.IsNonSystemUserContext()
            ? await _inner.ModifyPreferredSecondFactorAsync(request)
            : new ModifyResult(ModifyResultCode.UnauthorizedError, UNAUTHORIZED);

    public async Task<StartPasskeyVerificationResult> StartPasskeyReauthenticationAsync() =>
        _authorizationProvider.IsNonSystemUserContext()
            ? await _inner.StartPasskeyReauthenticationAsync()
            : new StartPasskeyVerificationResult(
                StartPasskeyVerificationResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null
            );
}
