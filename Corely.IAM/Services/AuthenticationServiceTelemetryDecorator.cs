using Corely.Common.Extensions;
using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Users.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class AuthenticationServiceTelemetryDecorator(
    IAuthenticationService inner,
    ILogger<AuthenticationServiceTelemetryDecorator> logger
) : IAuthenticationService
{
    private readonly IAuthenticationService _inner = inner.ThrowIfNull(nameof(inner));
    private readonly ILogger<AuthenticationServiceTelemetryDecorator> _logger = logger.ThrowIfNull(
        nameof(logger)
    );

    public async Task<SignInResult> SignInAsync(SignInRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => _inner.SignInAsync(request)
        );

    public async Task<SignInResult> SwitchAccountAsync(SwitchAccountRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            request,
            () => _inner.SwitchAccountAsync(request)
        );

    public async Task<RetrieveListResult<UserSession>> ListSessionsAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => _inner.ListSessionsAsync(),
            logResult: true
        );

    public async Task<ModifyResult> RevokeSessionAsync(RevokeSessionRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            request,
            () => _inner.RevokeSessionAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> RevokeOtherSessionsAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => _inner.RevokeOtherSessionsAsync(),
            logResult: true
        );

    public async Task<bool> SignOutAsync(SignOutRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            request,
            () => _inner.SignOutAsync(request),
            logResult: true
        );

    public async Task SignOutAllAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            _inner.SignOutAllAsync
        );

    public async Task<StartPasskeyVerificationResult> StartPasskeyMfaAsync(
        StartPasskeyMfaRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => _inner.StartPasskeyMfaAsync(request)
        );

    public async Task<SignInResult> VerifyMfaAsync(VerifyMfaRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => _inner.VerifyMfaAsync(request)
        );

    public async Task<SignInResult> CompleteEmailVerificationAsync(
        CompleteEmailVerificationRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => _inner.CompleteEmailVerificationAsync(request)
        );

    public async Task<SignInResult> SignInWithApiKeyAsync(SignInWithApiKeyRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => _inner.SignInWithApiKeyAsync(request)
        );

    public async Task<RenewAuthTokenResult> RenewAuthTokenAsync(RenewAuthTokenRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => _inner.RenewAuthTokenAsync(request)
        );

    public async Task<DeleteExpiredAuthTokensResult> DeleteExpiredAuthTokensAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => _inner.DeleteExpiredAuthTokensAsync(),
            logResult: true
        );

    public async Task<UserAuthTokenValidationResultCode> AuthenticateWithTokenAsync(
        string authToken
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => _inner.AuthenticateWithTokenAsync(authToken),
            logResult: true
        );

    public void AuthenticateAsSystem(string deviceId) => _inner.AuthenticateAsSystem(deviceId);
}
