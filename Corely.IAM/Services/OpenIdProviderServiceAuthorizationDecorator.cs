using Corely.Common.Extensions;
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

    private readonly IOpenIdProviderService _inner = inner.ThrowIfNull(nameof(inner));
    private readonly IAuthorizationProvider _authorizationProvider =
        authorizationProvider.ThrowIfNull(nameof(authorizationProvider));
    private readonly IAuditAccessProvider _auditAccessProvider = auditAccessProvider.ThrowIfNull(
        nameof(auditAccessProvider)
    );

    public async Task<IssueOAuthAuthorizationCodeResult> IssueOAuthAuthorizationCodeAsync(
        IssueOAuthAuthorizationCodeRequest request
    ) =>
        _authorizationProvider.IsNonSystemUserContext()
            ? await _inner.IssueOAuthAuthorizationCodeAsync(request)
            : new IssueOAuthAuthorizationCodeResult(
                IssueOAuthAuthorizationCodeResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null
            );

    public Task<RedeemOAuthAuthorizationCodeResult> RedeemOAuthAuthorizationCodeAsync(
        RedeemOAuthAuthorizationCodeRequest request
    ) => _inner.RedeemOAuthAuthorizationCodeAsync(request);

    public async Task<RetrieveSingleResult<OpenIdUserInfo>> GetUserInfoAsync() =>
        _authorizationProvider.IsNonSystemUserContext()
            ? await _inner.GetUserInfoAsync()
            : new RetrieveSingleResult<OpenIdUserInfo>(
                RetrieveResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null,
                null
            );

    public Task<AccountJsonWebKeySet> GetIssuerJsonWebKeySetAsync() =>
        _inner.GetIssuerJsonWebKeySetAsync();

    public async Task<ModifyResult> RotateIssuerKeyAsync() =>
        await HoldsSecuritySettingsUpdateAsync()
            ? await _inner.RotateIssuerKeyAsync()
            : new ModifyResult(ModifyResultCode.UnauthorizedError, UNAUTHORIZED_PLATFORM);

    public async Task<CompromiseAccountKeyResult> MarkIssuerKeyCompromisedAsync(int version) =>
        await HoldsSecuritySettingsUpdateAsync()
            ? await _inner.MarkIssuerKeyCompromisedAsync(version)
            : new CompromiseAccountKeyResult(
                CompromiseAccountKeyResultCode.UnauthorizedError,
                UNAUTHORIZED_PLATFORM
            );

    private Task<bool> HoldsSecuritySettingsUpdateAsync() =>
        _auditAccessProvider.HoldsInPlatformAccountAsync(
            AuthAction.Update,
            SecurityPolicy.RESOURCE_TYPE
        );
}
