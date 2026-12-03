using Corely.IAM.Audits.Providers;
using Corely.IAM.IdentityProviders.Enums;
using Corely.IAM.IdentityProviders.Models;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Users.Providers;

namespace Corely.IAM.Services;

internal class PlatformServiceAuthorizationDecorator(
    IPlatformService inner,
    IAuditAccessProvider auditAccessProvider,
    IUserContextProvider userContextProvider
) : IPlatformService
{
    private const string UNAUTHORIZED = "Unauthorized";

    public Task<BootstrapPlatformResult> BootstrapPlatformAsync(BootstrapPlatformRequest request) =>
        userContextProvider.GetUserContext() is null or { IsSystemContext: true }
            ? inner.BootstrapPlatformAsync(request)
            : Task.FromResult(
                new BootstrapPlatformResult(
                    BootstrapPlatformResultCode.UnauthorizedError,
                    "The platform is bootstrapped from the migration CLI or system context, never by a signed in caller",
                    null
                )
            );

    public Task<int> CompletePlatformOwnerPermissionsAsync() =>
        inner.CompletePlatformOwnerPermissionsAsync();

    public async Task<GetSecuritySettingsResult> GetSecuritySettingsAsync() =>
        await auditAccessProvider.HoldsInPlatformAccountAsync(
            AuthAction.Read,
            SecurityPolicy.RESOURCE_TYPE
        )
            ? await inner.GetSecuritySettingsAsync()
            : new GetSecuritySettingsResult(
                RetrieveResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null
            );

    public async Task<ModifyResult> UpdateSecuritySettingsAsync(SecurityPolicy settings) =>
        await auditAccessProvider.HoldsInPlatformAccountAsync(
            AuthAction.Update,
            SecurityPolicy.RESOURCE_TYPE
        )
            ? await inner.UpdateSecuritySettingsAsync(settings)
            : new ModifyResult(ModifyResultCode.UnauthorizedError, UNAUTHORIZED);

    public async Task<GetIdentityProvidersResult> GetIdentityProvidersAsync() =>
        await HoldsSecuritySettingsAsync(AuthAction.Read)
            ? await inner.GetIdentityProvidersAsync()
            : new GetIdentityProvidersResult(
                RetrieveResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null
            );

    public async Task<ModifyResult> UpdateIdentityProviderAsync(
        UpdateIdentityProviderRequest request
    ) =>
        await HoldsSecuritySettingsAsync(AuthAction.Update)
            ? await inner.UpdateIdentityProviderAsync(request)
            : new ModifyResult(ModifyResultCode.UnauthorizedError, UNAUTHORIZED);

    public async Task<CountSoleSignInUsersResult> CountSoleSignInUsersAsync(
        IdentityProviderType type
    ) =>
        await HoldsSecuritySettingsAsync(AuthAction.Read)
            ? await inner.CountSoleSignInUsersAsync(type)
            : new CountSoleSignInUsersResult(RetrieveResultCode.UnauthorizedError, UNAUTHORIZED, 0);

    public async Task<CountPasskeyOnlyUsersResult> CountPasskeyOnlyUsersAsync() =>
        await HoldsSecuritySettingsAsync(AuthAction.Read)
            ? await inner.CountPasskeyOnlyUsersAsync()
            : new CountPasskeyOnlyUsersResult(
                RetrieveResultCode.UnauthorizedError,
                UNAUTHORIZED,
                0
            );

    private Task<bool> HoldsSecuritySettingsAsync(AuthAction action) =>
        auditAccessProvider.HoldsInPlatformAccountAsync(action, SecurityPolicy.RESOURCE_TYPE);
}
