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
    public async Task<SignInResult> SignInAsync(SignInRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => inner.SignInAsync(request)
        );

    public async Task<SignInResult> SwitchAccountAsync(SwitchAccountRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            request,
            () => inner.SwitchAccountAsync(request)
        );

    public async Task<RetrieveListResult<UserSession>> ListSessionsAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => inner.ListSessionsAsync(),
            logResult: true
        );

    public async Task<ModifyResult> RevokeSessionAsync(RevokeSessionRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            request,
            () => inner.RevokeSessionAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> RevokeOtherSessionsAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => inner.RevokeOtherSessionsAsync(),
            logResult: true
        );

    public async Task<bool> SignOutAsync(SignOutRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            request,
            () => inner.SignOutAsync(request),
            logResult: true
        );

    public async Task SignOutAllAsync() =>
        await logger.ExecuteWithLoggingAsync(nameof(AuthenticationService), inner.SignOutAllAsync);

    public async Task<StartPasskeyVerificationResult> StartPasskeyMfaAsync(
        StartPasskeyMfaRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => inner.StartPasskeyMfaAsync(request)
        );

    public async Task<SignInResult> VerifyMfaAsync(VerifyMfaRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => inner.VerifyMfaAsync(request)
        );

    public async Task<SignInResult> CompleteEmailVerificationAsync(
        CompleteEmailVerificationRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => inner.CompleteEmailVerificationAsync(request)
        );

    public async Task<SignInResult> SignInWithApiKeyAsync(SignInWithApiKeyRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => inner.SignInWithApiKeyAsync(request)
        );

    public async Task<RenewAuthTokenResult> RenewAuthTokenAsync(RenewAuthTokenRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => inner.RenewAuthTokenAsync(request)
        );

    public async Task<DeleteExpiredAuthTokensResult> DeleteExpiredAuthTokensAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => inner.DeleteExpiredAuthTokensAsync(),
            logResult: true
        );

    public async Task<UserAuthTokenValidationResultCode> AuthenticateWithTokenAsync(
        string authToken
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuthenticationService),
            () => inner.AuthenticateWithTokenAsync(authToken),
            logResult: true
        );

    public void AuthenticateAsSystem(string deviceId) => inner.AuthenticateAsSystem(deviceId);
}
