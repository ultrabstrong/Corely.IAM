using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.BasicAuths.Entities;
using Corely.IAM.FederatedIdentities.Models;
using Corely.IAM.FederatedIdentities.Processors;
using Corely.IAM.IdentityProviders.Enums;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Providers;

namespace Corely.IAM.Services;

internal class FederatedIdentityService(
    IFederatedIdentityProcessor federatedIdentityProcessor,
    IReadonlyRepo<BasicAuthEntity> basicAuthRepo,
    IUserContextProvider userContextProvider,
    IAuthenticationProvider authenticationProvider
) : IFederatedIdentityService
{
    public async Task<AuthMethodsResult> GetAuthMethodsAsync()
    {
        var userId = userContextProvider.GetUserContext()!.User!.Id;
        return new AuthMethodsResult(
            AuthMethodsResultCode.Success,
            string.Empty,
            await basicAuthRepo.AnyAsync(b => b.UserId == userId),
            await federatedIdentityProcessor.ListAsync(userId)
        );
    }

    public async Task<UnlinkFederatedIdentityResult> UnlinkFederatedIdentityAsync(
        IdentityProviderType type
    )
    {
        var context = userContextProvider.GetUserContext()!;
        var result = await federatedIdentityProcessor.UnlinkAsync(context.User!.Id, type);
        if (result.ResultCode == UnlinkFederatedIdentityResultCode.Success)
        {
            await authenticationProvider.RevokeAllUserAuthTokensAsync(
                context.User.Id,
                context.AuthTokenId
            );
        }
        return result;
    }
}
