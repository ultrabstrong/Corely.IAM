using Corely.Common.Extensions;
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

    private readonly IOpenIdProviderService _inner = inner.ThrowIfNull(nameof(inner));
    private readonly IAuditProvider _auditProvider = auditProvider.ThrowIfNull(
        nameof(auditProvider)
    );

    public Task<IssueOAuthAuthorizationCodeResult> IssueOAuthAuthorizationCodeAsync(
        IssueOAuthAuthorizationCodeRequest request
    ) =>
        _auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Execute, User.RESOURCE_TYPE),
            () => _inner.IssueOAuthAuthorizationCodeAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RedeemOAuthAuthorizationCodeResult> RedeemOAuthAuthorizationCodeAsync(
        RedeemOAuthAuthorizationCodeRequest request
    ) =>
        _auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Execute, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => _inner.RedeemOAuthAuthorizationCodeAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<OpenIdUserInfo>> GetUserInfoAsync() =>
        _auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Read, User.RESOURCE_TYPE),
            _inner.GetUserInfoAsync,
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<AccountJsonWebKeySet> GetIssuerJsonWebKeySetAsync() =>
        _auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Read, SecurityPolicy.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            _inner.GetIssuerJsonWebKeySetAsync,
            _ => AuditOutcome.Of(RetrieveResultCode.Success)
        );

    public Task<ModifyResult> RotateIssuerKeyAsync() =>
        _auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, SecurityPolicy.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            _inner.RotateIssuerKeyAsync,
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<CompromiseAccountKeyResult> MarkIssuerKeyCompromisedAsync(int version) =>
        _auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, SecurityPolicy.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => _inner.MarkIssuerKeyCompromisedAsync(version),
            r => AuditOutcome.Of(r.ResultCode)
        );
}
