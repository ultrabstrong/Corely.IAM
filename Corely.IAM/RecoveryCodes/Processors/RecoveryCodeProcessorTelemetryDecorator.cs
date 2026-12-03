using Corely.IAM.Extensions;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.RecoveryCodes.Processors;

internal class RecoveryCodeProcessorTelemetryDecorator(
    IRecoveryCodeProcessor inner,
    ILogger<RecoveryCodeProcessorTelemetryDecorator> logger
) : IRecoveryCodeProcessor
{
    public async Task<string[]> IssueRecoveryCodesAsync(Guid userId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RecoveryCodeProcessor),
            new { userId },
            () => inner.IssueRecoveryCodesAsync(userId),
            logResult: false
        );

    public async Task<bool> VerifyRecoveryCodeAsync(Guid userId, string code) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RecoveryCodeProcessor),
            new { userId },
            () => inner.VerifyRecoveryCodeAsync(userId, code),
            logResult: true
        );

    public async Task<int> CountRemainingRecoveryCodesAsync(Guid userId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RecoveryCodeProcessor),
            new { userId },
            () => inner.CountRemainingRecoveryCodesAsync(userId),
            logResult: true
        );

    public async Task DeleteRecoveryCodesAsync(Guid userId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RecoveryCodeProcessor),
            new { userId },
            () => inner.DeleteRecoveryCodesAsync(userId)
        );
}
