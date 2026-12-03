using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Security.Processors;

internal class KeyRotationProcessorTelemetryDecorator(
    IKeyRotationProcessor inner,
    ILogger<KeyRotationProcessorTelemetryDecorator> logger
) : IKeyRotationProcessor
{
    public async Task<ModifyResult> RotateAccountKeyAsync(RotateAccountKeyRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(KeyRotationProcessor),
            request,
            () => inner.RotateAccountKeyAsync(request),
            logResult: true
        );

    public async Task<CompromiseAccountKeyResult> RotateCompromisedAccountKeyAsync(
        RotateCompromisedAccountKeyRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(KeyRotationProcessor),
            new { request.AccountId, request.KeyType },
            () => inner.RotateCompromisedAccountKeyAsync(request),
            logResult: true
        );

    public async Task<CompromiseAccountKeyResult> MarkAccountKeyCompromisedAsync(
        MarkAccountKeyCompromisedRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(KeyRotationProcessor),
            new
            {
                request.AccountId,
                request.KeyType,
                request.Version,
            },
            () => inner.MarkAccountKeyCompromisedAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> RotateCurrentUserKeyAsync(KeyType keyType) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(KeyRotationProcessor),
            keyType,
            () => inner.RotateCurrentUserKeyAsync(keyType),
            logResult: true
        );
}
