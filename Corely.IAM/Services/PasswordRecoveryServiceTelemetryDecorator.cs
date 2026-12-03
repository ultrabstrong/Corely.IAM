using Corely.IAM.Extensions;
using Corely.IAM.PasswordRecoveries.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class PasswordRecoveryServiceTelemetryDecorator(
    IPasswordRecoveryService inner,
    ILogger<PasswordRecoveryServiceTelemetryDecorator> logger
) : IPasswordRecoveryService
{
    public async Task<RequestPasswordRecoveryResult> RequestPasswordRecoveryAsync(
        RequestPasswordRecoveryRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasswordRecoveryService),
            request,
            () => inner.RequestPasswordRecoveryAsync(request),
            logResult: true
        );

    public async Task<ValidatePasswordRecoveryTokenResult> ValidatePasswordRecoveryTokenAsync(
        ValidatePasswordRecoveryTokenRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasswordRecoveryService),
            request,
            () => inner.ValidatePasswordRecoveryTokenAsync(request),
            logResult: true
        );

    public async Task<ResetPasswordWithRecoveryResult> ResetPasswordWithRecoveryAsync(
        ResetPasswordWithRecoveryRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasswordRecoveryService),
            request,
            () => inner.ResetPasswordWithRecoveryAsync(request),
            logResult: true
        );
}
