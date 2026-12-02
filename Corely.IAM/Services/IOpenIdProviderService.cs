using Corely.IAM.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Security.Models;

namespace Corely.IAM.Services;

public interface IOpenIdProviderService
{
    Task<IssueOAuthAuthorizationCodeResult> IssueOAuthAuthorizationCodeAsync(
        IssueOAuthAuthorizationCodeRequest request
    );
    Task<RedeemOAuthAuthorizationCodeResult> RedeemOAuthAuthorizationCodeAsync(
        RedeemOAuthAuthorizationCodeRequest request
    );
    Task<RetrieveSingleResult<OpenIdUserInfo>> GetUserInfoAsync();
    Task<AccountJsonWebKeySet> GetIssuerJsonWebKeySetAsync();
    Task<ModifyResult> RotateIssuerKeyAsync();
    Task<CompromiseAccountKeyResult> MarkIssuerKeyCompromisedAsync(int version);
}
