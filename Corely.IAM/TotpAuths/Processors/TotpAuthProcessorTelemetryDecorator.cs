using Corely.IAM.Extensions;
using Corely.IAM.TotpAuths.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.TotpAuths.Processors;

internal class TotpAuthProcessorTelemetryDecorator(
    ITotpAuthProcessor inner,
    ILogger<TotpAuthProcessorTelemetryDecorator> logger
) : ITotpAuthProcessor
{
    public async Task<EnableTotpResult> EnableTotpAsync(
        Guid userId,
        string issuer,
        string userLabel
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(TotpAuthProcessor),
            new
            {
                userId,
                issuer,
                userLabel,
            },
            () => inner.EnableTotpAsync(userId, issuer, userLabel),
            logResult: false
        );

    public async Task<ConfirmTotpResult> ConfirmTotpAsync(Guid userId, string code) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(TotpAuthProcessor),
            new { userId },
            () => inner.ConfirmTotpAsync(userId, code),
            logResult: true
        );

    public async Task<DisableTotpResult> DisableTotpAsync(Guid userId, string code) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(TotpAuthProcessor),
            new { userId },
            () => inner.DisableTotpAsync(userId, code),
            logResult: true
        );

    public async Task<bool> VerifyTotpCodeAsync(Guid userId, string code) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(TotpAuthProcessor),
            new { userId },
            () => inner.VerifyTotpCodeAsync(userId, code),
            logResult: true
        );

    public async Task<bool> IsTotpEnabledAsync(Guid userId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(TotpAuthProcessor),
            new { userId },
            () => inner.IsTotpEnabledAsync(userId),
            logResult: true
        );
}
