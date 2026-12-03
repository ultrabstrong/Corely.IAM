using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.Users.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class MfaServiceTelemetryDecorator(
    IMfaService inner,
    ILogger<MfaServiceTelemetryDecorator> logger
) : IMfaService
{
    public async Task<EnableTotpResult> EnableTotpAsync(EnableTotpRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            request,
            () => inner.EnableTotpAsync(request),
            logResult: false
        );

    public async Task<ConfirmTotpResult> ConfirmTotpAsync(ConfirmTotpRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            request,
            () => inner.ConfirmTotpAsync(request),
            logResult: true
        );

    public async Task<DisableTotpResult> DisableTotpAsync(DisableTotpRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            request,
            () => inner.DisableTotpAsync(request),
            logResult: true
        );

    public async Task<RegenerateRecoveryCodesResult> RegenerateRecoveryCodesAsync(
        RegenerateRecoveryCodesRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            request,
            () => inner.RegenerateRecoveryCodesAsync(request),
            logResult: false
        );

    public async Task<SecondFactorStatusResult> GetSecondFactorStatusAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            inner.GetSecondFactorStatusAsync,
            logResult: true
        );

    public async Task<ModifyResult> ModifyPreferredSecondFactorAsync(
        UpdatePreferredSecondFactorRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            request,
            () => inner.ModifyPreferredSecondFactorAsync(request),
            logResult: true
        );

    public async Task<StartPasskeyVerificationResult> StartPasskeyReauthenticationAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            inner.StartPasskeyReauthenticationAsync,
            logResult: false
        );
}
