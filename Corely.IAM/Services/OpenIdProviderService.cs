using Corely.Common.Extensions;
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
    private readonly IOAuthAuthorizationCodeProcessor _codeProcessor = codeProcessor.ThrowIfNull(
        nameof(codeProcessor)
    );
    private readonly IIssuerKeyProcessor _issuerKeyProcessor = issuerKeyProcessor.ThrowIfNull(
        nameof(issuerKeyProcessor)
    );
    private readonly IReadonlyRepo<UserEntity> _userRepo = userRepo.ThrowIfNull(nameof(userRepo));
    private readonly IUserContextProvider _userContextProvider = userContextProvider.ThrowIfNull(
        nameof(userContextProvider)
    );

    public Task<IssueOAuthAuthorizationCodeResult> IssueOAuthAuthorizationCodeAsync(
        IssueOAuthAuthorizationCodeRequest request
    ) => _codeProcessor.IssueAsync(request);

    public Task<RedeemOAuthAuthorizationCodeResult> RedeemOAuthAuthorizationCodeAsync(
        RedeemOAuthAuthorizationCodeRequest request
    ) => _codeProcessor.RedeemAsync(request);

    public async Task<RetrieveSingleResult<OpenIdUserInfo>> GetUserInfoAsync()
    {
        var userId = _userContextProvider.GetUserContext()?.User?.Id;
        var user = userId is { } id ? await _userRepo.GetAsync(u => u.Id == id) : null;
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
        _issuerKeyProcessor.GetJsonWebKeySetAsync();

    public Task<ModifyResult> RotateIssuerKeyAsync() => _issuerKeyProcessor.RotateAsync();

    public Task<CompromiseAccountKeyResult> MarkIssuerKeyCompromisedAsync(int version) =>
        _issuerKeyProcessor.MarkCompromisedAsync(version);
}
