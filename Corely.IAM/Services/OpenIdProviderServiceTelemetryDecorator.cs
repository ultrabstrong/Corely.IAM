using Corely.Common.Extensions;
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
    private readonly IOpenIdProviderService _inner = inner.ThrowIfNull(nameof(inner));
    private readonly ILogger<OpenIdProviderServiceTelemetryDecorator> _logger = logger.ThrowIfNull(
        nameof(logger)
    );

    public async Task<IssueOAuthAuthorizationCodeResult> IssueOAuthAuthorizationCodeAsync(
        IssueOAuthAuthorizationCodeRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(OpenIdProviderService),
            new { request.OAuthClientId, request.Scopes },
            () => _inner.IssueOAuthAuthorizationCodeAsync(request),
            logResult: false
        );

    public async Task<RedeemOAuthAuthorizationCodeResult> RedeemOAuthAuthorizationCodeAsync(
        RedeemOAuthAuthorizationCodeRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(OpenIdProviderService),
            new { request.OAuthClientId },
            () => _inner.RedeemOAuthAuthorizationCodeAsync(request),
            logResult: false
        );

    public async Task<RetrieveSingleResult<OpenIdUserInfo>> GetUserInfoAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(OpenIdProviderService),
            _inner.GetUserInfoAsync,
            logResult: false
        );

    public async Task<AccountJsonWebKeySet> GetIssuerJsonWebKeySetAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(OpenIdProviderService),
            _inner.GetIssuerJsonWebKeySetAsync,
            logResult: true
        );

    public async Task<ModifyResult> RotateIssuerKeyAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(OpenIdProviderService),
            _inner.RotateIssuerKeyAsync,
            logResult: true
        );

    public async Task<CompromiseAccountKeyResult> MarkIssuerKeyCompromisedAsync(int version) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(OpenIdProviderService),
            new { version },
            () => _inner.MarkIssuerKeyCompromisedAsync(version),
            logResult: true
        );
}
