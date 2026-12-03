using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.OAuthAuthorizationCodes.Processors;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Processors;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Providers;

namespace Corely.IAM.Services;

internal class OpenIdProviderService(
    IOAuthAuthorizationCodeProcessor codeProcessor,
    IIssuerKeyProcessor issuerKeyProcessor,
    IReadonlyRepo<UserEntity> userRepo,
    IUserContextProvider userContextProvider
) : IOpenIdProviderService
{
    public Task<IssueOAuthAuthorizationCodeResult> IssueOAuthAuthorizationCodeAsync(
        IssueOAuthAuthorizationCodeRequest request
    ) => codeProcessor.IssueAsync(request);

    public Task<RedeemOAuthAuthorizationCodeResult> RedeemOAuthAuthorizationCodeAsync(
        RedeemOAuthAuthorizationCodeRequest request
    ) => codeProcessor.RedeemAsync(request);

    public async Task<RetrieveSingleResult<OpenIdUserInfo>> GetUserInfoAsync()
    {
        var userId = userContextProvider.GetUserContext()?.User?.Id;
        var user = userId is { } id ? await userRepo.GetAsync(u => u.Id == id) : null;
        return user is null
            ? new RetrieveSingleResult<OpenIdUserInfo>(
                RetrieveResultCode.NotFoundError,
                "User not found",
                null,
                null
            )
            : new RetrieveSingleResult<OpenIdUserInfo>(
                RetrieveResultCode.Success,
                string.Empty,
                new OpenIdUserInfo(
                    user.Id,
                    user.Username,
                    user.Email,
                    user.EmailVerifiedUtc is not null
                ),
                null
            );
    }

    public Task<AccountJsonWebKeySet> GetIssuerJsonWebKeySetAsync() =>
        issuerKeyProcessor.GetJsonWebKeySetAsync();

    public Task<ModifyResult> RotateIssuerKeyAsync() => issuerKeyProcessor.RotateAsync();

    public Task<CompromiseAccountKeyResult> MarkIssuerKeyCompromisedAsync(int version) =>
        issuerKeyProcessor.MarkCompromisedAsync(version);
}
