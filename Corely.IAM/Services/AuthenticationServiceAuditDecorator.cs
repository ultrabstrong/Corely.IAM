using Corely.IAM.Accounts.Models;
using Corely.IAM.ApiKeys.Models;
using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

internal class AuthenticationServiceAuditDecorator(
    IAuthenticationService inner,
    IAuditProvider auditProvider
) : IAuthenticationService
{
    private const string SERVICE = nameof(IAuthenticationService);

    public Task<SignInResult> SignInAsync(SignInRequest request) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Execute) with
            {
                AccountId = request.AccountId ?? Guid.Empty,
                ActorUsername = request.Username,
            },
            () => inner.SignInAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<StartPasskeyVerificationResult> StartPasskeyMfaAsync(
        StartPasskeyMfaRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Execute, User.RESOURCE_TYPE)
            {
                ActorMfaChallengeToken = request.MfaChallengeToken,
            },
            () => inner.StartPasskeyMfaAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<SignInResult> VerifyMfaAsync(VerifyMfaRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Execute, User.RESOURCE_TYPE)
            {
                ActorMfaChallengeToken = request.MfaChallengeToken,
            },
            () => inner.VerifyMfaAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<SignInResult> CompleteEmailVerificationAsync(
        CompleteEmailVerificationRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Execute, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.CompleteEmailVerificationAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<SignInResult> SignInWithApiKeyAsync(SignInWithApiKeyRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Execute, ApiKey.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.SignInWithApiKeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RenewAuthTokenResult> RenewAuthTokenAsync(RenewAuthTokenRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Read, User.RESOURCE_TYPE),
            () => inner.RenewAuthTokenAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<SignInResult> SwitchAccountAsync(SwitchAccountRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Execute, Account.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.AccountId],
            },
            () => inner.SwitchAccountAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveListResult<UserSession>> ListSessionsAsync() =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Read),
            () => inner.ListSessionsAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> RevokeSessionAsync(RevokeSessionRequest request) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Update),
            () => inner.RevokeSessionAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> RevokeOtherSessionsAsync() =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Update),
            () => inner.RevokeOtherSessionsAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<bool> SignOutAsync(SignOutRequest request) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Execute),
            () => inner.SignOutAsync(request),
            signedOut => new AuditOutcome(
                signedOut ? AuditEntry.SUCCESS_RESULT_CODE : AuditEntry.FAILED_RESULT_CODE
            )
        );

    public Task SignOutAllAsync() =>
        auditProvider.RecordAsync(OnUser(AuthAction.Execute), () => inner.SignOutAllAsync());

    public Task<DeleteExpiredAuthTokensResult> DeleteExpiredAuthTokensAsync() =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Delete),
            () => inner.DeleteExpiredAuthTokensAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<UserAuthTokenValidationResultCode> AuthenticateWithTokenAsync(string authToken) =>
        inner.AuthenticateWithTokenAsync(authToken);

    public void AuthenticateAsSystem(string deviceId) => inner.AuthenticateAsSystem(deviceId);

    private static AuditCall OnUser(AuthAction action) =>
        new(SERVICE, action, User.RESOURCE_TYPE) { AccountId = Guid.Empty };
}
