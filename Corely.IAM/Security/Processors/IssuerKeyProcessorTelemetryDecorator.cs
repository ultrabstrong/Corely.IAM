using Corely.Common.Extensions;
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
    private readonly IIssuerKeyProcessor _inner = inner.ThrowIfNull(nameof(inner));
    private readonly ILogger<IssuerKeyProcessorTelemetryDecorator> _logger = logger.ThrowIfNull(
        nameof(logger)
    );

    public async Task<IssuerAsymmetricKeyEntity> GetSigningKeyAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(IssuerKeyProcessor),
            _inner.GetSigningKeyAsync,
            logResult: false
        );

    public async Task<AccountJsonWebKeySet> GetJsonWebKeySetAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(IssuerKeyProcessor),
            _inner.GetJsonWebKeySetAsync,
            logResult: true
        );

    public async Task<ModifyResult> RotateAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(IssuerKeyProcessor),
            _inner.RotateAsync,
            logResult: true
        );

    public async Task<CompromiseAccountKeyResult> MarkCompromisedAsync(int version) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(IssuerKeyProcessor),
            version,
            () => _inner.MarkCompromisedAsync(version),
            logResult: true
        );
}
