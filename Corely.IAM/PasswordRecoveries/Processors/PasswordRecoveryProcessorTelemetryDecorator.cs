using Corely.IAM.Extensions;
using Corely.IAM.PasswordRecoveries.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.PasswordRecoveries.Processors;

internal class PasswordRecoveryProcessorTelemetryDecorator(
    IPasswordRecoveryProcessor inner,
    ILogger<PasswordRecoveryProcessorTelemetryDecorator> logger
) : IPasswordRecoveryProcessor
{
    public async Task<RequestPasswordRecoveryResult> RequestPasswordRecoveryAsync(
        RequestPasswordRecoveryRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasswordRecoveryProcessor),
            request,
            () => inner.RequestPasswordRecoveryAsync(request),
            logResult: true
        );

    public async Task<ValidatePasswordRecoveryTokenResult> ValidatePasswordRecoveryTokenAsync(
        ValidatePasswordRecoveryTokenRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasswordRecoveryProcessor),
            request,
            () => inner.ValidatePasswordRecoveryTokenAsync(request),
            logResult: true
        );

    public async Task<ResetPasswordWithRecoveryResult> ResetPasswordWithRecoveryAsync(
        ResetPasswordWithRecoveryRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasswordRecoveryProcessor),
            request,
            () => inner.ResetPasswordWithRecoveryAsync(request),
            logResult: true
        );
}
