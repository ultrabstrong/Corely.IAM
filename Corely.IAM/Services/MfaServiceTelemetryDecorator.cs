using Corely.Common.Extensions;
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
    private readonly IMfaService _inner = inner.ThrowIfNull(nameof(inner));
    private readonly ILogger<MfaServiceTelemetryDecorator> _logger = logger.ThrowIfNull(
        nameof(logger)
    );

    public async Task<EnableTotpResult> EnableTotpAsync(EnableTotpRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            request,
            () => _inner.EnableTotpAsync(request),
            logResult: false
        );

    public async Task<ConfirmTotpResult> ConfirmTotpAsync(ConfirmTotpRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            request,
            () => _inner.ConfirmTotpAsync(request),
            logResult: true
        );

    public async Task<DisableTotpResult> DisableTotpAsync(DisableTotpRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            request,
            () => _inner.DisableTotpAsync(request),
            logResult: true
        );

    public async Task<RegenerateRecoveryCodesResult> RegenerateRecoveryCodesAsync(
        RegenerateRecoveryCodesRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            request,
            () => _inner.RegenerateRecoveryCodesAsync(request),
            logResult: false
        );

    public async Task<SecondFactorStatusResult> GetSecondFactorStatusAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            _inner.GetSecondFactorStatusAsync,
            logResult: true
        );

    public async Task<ModifyResult> ModifyPreferredSecondFactorAsync(
        UpdatePreferredSecondFactorRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            request,
            () => _inner.ModifyPreferredSecondFactorAsync(request),
            logResult: true
        );

    public async Task<StartPasskeyVerificationResult> StartPasskeyReauthenticationAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(MfaService),
            _inner.StartPasskeyReauthenticationAsync,
            logResult: false
        );
}
