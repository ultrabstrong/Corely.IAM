using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Security.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class OpenIdProviderServiceTelemetryDecorator(
    IOpenIdProviderService inner,
    ILogger<OpenIdProviderServiceTelemetryDecorator> logger
) : IOpenIdProviderService
{
    public async Task<IssueOAuthAuthorizationCodeResult> IssueOAuthAuthorizationCodeAsync(
        IssueOAuthAuthorizationCodeRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(OpenIdProviderService),
            new { request.OAuthClientId, request.Scopes },
            () => inner.IssueOAuthAuthorizationCodeAsync(request),
            logResult: false
        );

    public async Task<RedeemOAuthAuthorizationCodeResult> RedeemOAuthAuthorizationCodeAsync(
        RedeemOAuthAuthorizationCodeRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(OpenIdProviderService),
            new { request.OAuthClientId },
            () => inner.RedeemOAuthAuthorizationCodeAsync(request),
            logResult: false
        );

    public async Task<RetrieveSingleResult<OpenIdUserInfo>> GetUserInfoAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(OpenIdProviderService),
            inner.GetUserInfoAsync,
            logResult: false
        );

    public async Task<AccountJsonWebKeySet> GetIssuerJsonWebKeySetAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(OpenIdProviderService),
            inner.GetIssuerJsonWebKeySetAsync,
            logResult: true
        );

    public async Task<ModifyResult> RotateIssuerKeyAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(OpenIdProviderService),
            inner.RotateIssuerKeyAsync,
            logResult: true
        );

    public async Task<CompromiseAccountKeyResult> MarkIssuerKeyCompromisedAsync(int version) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(OpenIdProviderService),
            new { version },
            () => inner.MarkIssuerKeyCompromisedAsync(version),
            logResult: true
        );
}
