using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Security.Processors;

internal class IssuerKeyProcessorTelemetryDecorator(
    IIssuerKeyProcessor inner,
    ILogger<IssuerKeyProcessorTelemetryDecorator> logger
) : IIssuerKeyProcessor
{
    public async Task<IssuerAsymmetricKeyEntity> GetSigningKeyAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(IssuerKeyProcessor),
            inner.GetSigningKeyAsync,
            logResult: false
        );

    public async Task<AccountJsonWebKeySet> GetJsonWebKeySetAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(IssuerKeyProcessor),
            inner.GetJsonWebKeySetAsync,
            logResult: true
        );

    public async Task<ModifyResult> RotateAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(IssuerKeyProcessor),
            inner.RotateAsync,
            logResult: true
        );

    public async Task<CompromiseAccountKeyResult> MarkCompromisedAsync(int version) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(IssuerKeyProcessor),
            version,
            () => inner.MarkCompromisedAsync(version),
            logResult: true
        );
}
