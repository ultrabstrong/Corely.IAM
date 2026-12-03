using Corely.IAM.Extensions;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.OAuthAuthorizationCodes.Processors;

internal class OAuthAuthorizationCodeProcessorTelemetryDecorator(
    IOAuthAuthorizationCodeProcessor inner,
    ILogger<OAuthAuthorizationCodeProcessorTelemetryDecorator> logger
) : IOAuthAuthorizationCodeProcessor
{
    public async Task<IssueOAuthAuthorizationCodeResult> IssueAsync(
        IssueOAuthAuthorizationCodeRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(OAuthAuthorizationCodeProcessor),
            request.OAuthClientId,
            () => inner.IssueAsync(request),
            logResult: false
        );

    public async Task<RedeemOAuthAuthorizationCodeResult> RedeemAsync(
        RedeemOAuthAuthorizationCodeRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(OAuthAuthorizationCodeProcessor),
            request.OAuthClientId,
            () => inner.RedeemAsync(request),
            logResult: false
        );
}
