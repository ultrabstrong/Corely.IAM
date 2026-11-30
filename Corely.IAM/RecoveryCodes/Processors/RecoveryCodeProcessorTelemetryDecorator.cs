using Corely.Common.Extensions;
using Corely.IAM.Extensions;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.RecoveryCodes.Processors;

internal class RecoveryCodeProcessorTelemetryDecorator(
    IRecoveryCodeProcessor inner,
    ILogger<RecoveryCodeProcessorTelemetryDecorator> logger
) : IRecoveryCodeProcessor
{
    private readonly IRecoveryCodeProcessor _inner = inner.ThrowIfNull(nameof(inner));
    private readonly ILogger<RecoveryCodeProcessorTelemetryDecorator> _logger = logger.ThrowIfNull(
        nameof(logger)
    );

    public async Task<string[]> IssueRecoveryCodesAsync(Guid userId) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RecoveryCodeProcessor),
            new { userId },
            () => _inner.IssueRecoveryCodesAsync(userId),
            logResult: false
        );

    public async Task<bool> VerifyRecoveryCodeAsync(Guid userId, string code) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RecoveryCodeProcessor),
            new { userId },
            () => _inner.VerifyRecoveryCodeAsync(userId, code),
            logResult: true
        );

    public async Task<int> CountRemainingRecoveryCodesAsync(Guid userId) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RecoveryCodeProcessor),
            new { userId },
            () => _inner.CountRemainingRecoveryCodesAsync(userId),
            logResult: true
        );

    public async Task DeleteRecoveryCodesAsync(Guid userId) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RecoveryCodeProcessor),
            new { userId },
            () => _inner.DeleteRecoveryCodesAsync(userId)
        );
}
