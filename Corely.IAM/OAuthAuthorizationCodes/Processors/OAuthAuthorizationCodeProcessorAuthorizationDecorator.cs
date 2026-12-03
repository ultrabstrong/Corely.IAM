using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.OAuthAuthorizationCodes.Processors;

internal class OAuthAuthorizationCodeProcessorAuthorizationDecorator(
    IOAuthAuthorizationCodeProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IOAuthAuthorizationCodeProcessor
{
    public async Task<IssueOAuthAuthorizationCodeResult> IssueAsync(
        IssueOAuthAuthorizationCodeRequest request
    ) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.IssueAsync(request)
            : new IssueOAuthAuthorizationCodeResult(
                IssueOAuthAuthorizationCodeResultCode.UnauthorizedError,
                "Only a signed in user can sign an app in as themselves",
                null
            );

    public Task<RedeemOAuthAuthorizationCodeResult> RedeemAsync(
        RedeemOAuthAuthorizationCodeRequest request
    ) => inner.RedeemAsync(request);
}
