using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

internal class OpenIdProviderServiceAuditDecorator(
    IOpenIdProviderService inner,
    IAuditProvider auditProvider
) : IOpenIdProviderService
{
    private const string SERVICE = nameof(IOpenIdProviderService);
    internal const string REVOKE_REPLACED_DEVICE_SESSIONS_OPERATION =
        "RevokeReplacedDeviceSessions";

    public Task<IssueOAuthAuthorizationCodeResult> IssueOAuthAuthorizationCodeAsync(
        IssueOAuthAuthorizationCodeRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Execute, User.RESOURCE_TYPE),
            () => inner.IssueOAuthAuthorizationCodeAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public async Task<RedeemOAuthAuthorizationCodeResult> RedeemOAuthAuthorizationCodeAsync(
        RedeemOAuthAuthorizationCodeRequest request
    )
    {
        var result = await auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Execute, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.RedeemOAuthAuthorizationCodeAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );
        if (result is { ReplacedSessions: > 0 })
            await auditProvider.RecordAsync(
                new AuditCall(SERVICE, AuthAction.Update, User.RESOURCE_TYPE)
                {
                    AccountId = Guid.Empty,
                },
                () => Task.FromResult(result),
                r => new AuditOutcome(AuditEntry.SUCCESS_RESULT_CODE) { ActorUserId = r.UserId },
                REVOKE_REPLACED_DEVICE_SESSIONS_OPERATION
            );
        return result;
    }

    public Task<RetrieveSingleResult<OpenIdUserInfo>> GetUserInfoAsync() =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Read, User.RESOURCE_TYPE),
            inner.GetUserInfoAsync,
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<AccountJsonWebKeySet> GetIssuerJsonWebKeySetAsync() =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Read, SecurityPolicy.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            inner.GetIssuerJsonWebKeySetAsync,
            _ => AuditOutcome.Of(RetrieveResultCode.Success)
        );

    public Task<ModifyResult> RotateIssuerKeyAsync() =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, SecurityPolicy.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            inner.RotateIssuerKeyAsync,
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<CompromiseAccountKeyResult> MarkIssuerKeyCompromisedAsync(int version) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, SecurityPolicy.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.MarkIssuerKeyCompromisedAsync(version),
            r => AuditOutcome.Of(r.ResultCode)
        );
}
