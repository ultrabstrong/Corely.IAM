using Corely.Common.Extensions;
using Corely.IAM.Extensions;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.OAuthAuthorizationCodes.Processors;

internal class OAuthAuthorizationCodeProcessorTelemetryDecorator(
    IOAuthAuthorizationCodeProcessor inner,
    ILogger<OAuthAuthorizationCodeProcessorTelemetryDecorator> logger
) : IOAuthAuthorizationCodeProcessor
{
    private readonly IOAuthAuthorizationCodeProcessor _inner = inner.ThrowIfNull(nameof(inner));
    private readonly ILogger<OAuthAuthorizationCodeProcessorTelemetryDecorator> _logger =
        logger.ThrowIfNull(nameof(logger));

    public async Task<IssueOAuthAuthorizationCodeResult> IssueAsync(
        IssueOAuthAuthorizationCodeRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(OAuthAuthorizationCodeProcessor),
            request.OAuthClientId,
            () => _inner.IssueAsync(request),
            logResult: false
        );

    public async Task<RedeemOAuthAuthorizationCodeResult> RedeemAsync(
        RedeemOAuthAuthorizationCodeRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(OAuthAuthorizationCodeProcessor),
            request.OAuthClientId,
            () => _inner.RedeemAsync(request),
            logResult: false
        );
}
