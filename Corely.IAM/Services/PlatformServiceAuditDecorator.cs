using Corely.IAM.Accounts.Models;
using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.IdentityProviders.Enums;
using Corely.IAM.IdentityProviders.Models;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Enums;

namespace Corely.IAM.Services;

internal class PlatformServiceAuditDecorator(IPlatformService inner, IAuditProvider auditProvider)
    : IPlatformService
{
    private const string SERVICE = nameof(IPlatformService);

    public Task<BootstrapPlatformResult> BootstrapPlatformAsync(BootstrapPlatformRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Create, Account.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.BootstrapPlatformAsync(request),
            r =>
                AuditOutcome.Of(r.ResultCode, r.Credentials?.AccountId) with
                {
                    AccountId = r.Credentials?.AccountId,
                }
        );

    public Task<int> CompletePlatformOwnerPermissionsAsync() =>
        inner.CompletePlatformOwnerPermissionsAsync();

    public Task<GetSecuritySettingsResult> GetSecuritySettingsAsync() =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Read, SecurityPolicy.RESOURCE_TYPE),
            () => inner.GetSecuritySettingsAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> UpdateSecuritySettingsAsync(SecurityPolicy settings) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, SecurityPolicy.RESOURCE_TYPE),
            () => inner.UpdateSecuritySettingsAsync(settings),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<GetIdentityProvidersResult> GetIdentityProvidersAsync() =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Read, SecurityPolicy.RESOURCE_TYPE),
            inner.GetIdentityProvidersAsync,
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> UpdateIdentityProviderAsync(UpdateIdentityProviderRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, SecurityPolicy.RESOURCE_TYPE),
            () => inner.UpdateIdentityProviderAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<CountPasskeyOnlyUsersResult> CountPasskeyOnlyUsersAsync() =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Read, SecurityPolicy.RESOURCE_TYPE),
            () => inner.CountPasskeyOnlyUsersAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<CountSoleSignInUsersResult> CountSoleSignInUsersAsync(IdentityProviderType type) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Read, SecurityPolicy.RESOURCE_TYPE),
            () => inner.CountSoleSignInUsersAsync(type),
            r => AuditOutcome.Of(r.ResultCode)
        );
}
