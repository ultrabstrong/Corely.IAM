using Corely.IAM.Audits.Providers;
using Corely.IAM.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.Services;

internal class OpenIdProviderServiceAuthorizationDecorator(
    IOpenIdProviderService inner,
    IAuthorizationProvider authorizationProvider,
    IAuditAccessProvider auditAccessProvider
) : IOpenIdProviderService
{
    private const string UNAUTHORIZED = "A signed in user is required";
    private const string UNAUTHORIZED_PLATFORM =
        "Update on the platform security settings is required";

    public async Task<IssueOAuthAuthorizationCodeResult> IssueOAuthAuthorizationCodeAsync(
        IssueOAuthAuthorizationCodeRequest request
    ) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.IssueOAuthAuthorizationCodeAsync(request)
            : new IssueOAuthAuthorizationCodeResult(
                IssueOAuthAuthorizationCodeResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null
            );

    public Task<RedeemOAuthAuthorizationCodeResult> RedeemOAuthAuthorizationCodeAsync(
        RedeemOAuthAuthorizationCodeRequest request
    ) => inner.RedeemOAuthAuthorizationCodeAsync(request);

    public async Task<RetrieveSingleResult<OpenIdUserInfo>> GetUserInfoAsync() =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.GetUserInfoAsync()
            : new RetrieveSingleResult<OpenIdUserInfo>(
                RetrieveResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null,
                null
            );

    public Task<AccountJsonWebKeySet> GetIssuerJsonWebKeySetAsync() =>
        inner.GetIssuerJsonWebKeySetAsync();

    public async Task<ModifyResult> RotateIssuerKeyAsync() =>
        await HoldsSecuritySettingsUpdateAsync()
            ? await inner.RotateIssuerKeyAsync()
            : new ModifyResult(ModifyResultCode.UnauthorizedError, UNAUTHORIZED_PLATFORM);

    public async Task<CompromiseAccountKeyResult> MarkIssuerKeyCompromisedAsync(int version) =>
        await HoldsSecuritySettingsUpdateAsync()
            ? await inner.MarkIssuerKeyCompromisedAsync(version)
            : new CompromiseAccountKeyResult(
                CompromiseAccountKeyResultCode.UnauthorizedError,
                UNAUTHORIZED_PLATFORM
            );

    private Task<bool> HoldsSecuritySettingsUpdateAsync() =>
        auditAccessProvider.HoldsInPlatformAccountAsync(
            AuthAction.Update,
            SecurityPolicy.RESOURCE_TYPE
        );
}
