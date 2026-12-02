using Corely.IAM.OAuthAuthorizationCodes.Models;

namespace Corely.IAM.OAuthAuthorizationCodes.Processors;

internal interface IOAuthAuthorizationCodeProcessor
{
    Task<IssueOAuthAuthorizationCodeResult> IssueAsync(IssueOAuthAuthorizationCodeRequest request);
    Task<RedeemOAuthAuthorizationCodeResult> RedeemAsync(
        RedeemOAuthAuthorizationCodeRequest request
    );
}
