using Corely.IAM.FederatedIdentities.Models;
using Corely.IAM.IdentityProviders.Enums;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.Services;

internal class FederatedIdentityServiceAuthorizationDecorator(
    IFederatedIdentityService inner,
    IAuthorizationProvider authorizationProvider
) : IFederatedIdentityService
{
    private const string UNAUTHORIZED = "Unauthorized";

    public async Task<AuthMethodsResult> GetAuthMethodsAsync() =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.GetAuthMethodsAsync()
            : new AuthMethodsResult(
                AuthMethodsResultCode.UnauthorizedError,
                UNAUTHORIZED,
                false,
                []
            );

    public async Task<UnlinkFederatedIdentityResult> UnlinkFederatedIdentityAsync(
        IdentityProviderType type
    ) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.UnlinkFederatedIdentityAsync(type)
            : new UnlinkFederatedIdentityResult(
                UnlinkFederatedIdentityResultCode.UnauthorizedError,
                UNAUTHORIZED
            );
}
