using Corely.Common.Extensions;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.OAuthAuthorizationCodes.Processors;

internal class OAuthAuthorizationCodeProcessorAuthorizationDecorator(
    IOAuthAuthorizationCodeProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IOAuthAuthorizationCodeProcessor
{
    private readonly IOAuthAuthorizationCodeProcessor _inner = inner.ThrowIfNull(nameof(inner));
    private readonly IAuthorizationProvider _authorizationProvider =
        authorizationProvider.ThrowIfNull(nameof(authorizationProvider));

    public async Task<IssueOAuthAuthorizationCodeResult> IssueAsync(
        IssueOAuthAuthorizationCodeRequest request
    ) =>
        _authorizationProvider.IsNonSystemUserContext()
            ? await _inner.IssueAsync(request)
            : new IssueOAuthAuthorizationCodeResult(
                IssueOAuthAuthorizationCodeResultCode.UnauthorizedError,
                "Only a signed in user can sign an app in as themselves",
                null
            );

    public Task<RedeemOAuthAuthorizationCodeResult> RedeemAsync(
        RedeemOAuthAuthorizationCodeRequest request
    ) => _inner.RedeemAsync(request);
}
