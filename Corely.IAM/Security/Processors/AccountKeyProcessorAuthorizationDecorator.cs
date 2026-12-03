using Corely.IAM.Accounts.Models;
using Corely.IAM.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.Security.Processors;

internal class AccountKeyProcessorAuthorizationDecorator(
    IAccountKeyProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IAccountKeyProcessor
{
    public Task<GetResult<AccountJsonWebKeySet>> GetJsonWebKeySetAsync(Guid accountId) =>
        inner.GetJsonWebKeySetAsync(accountId);

    public async Task<RevealAccountKeyResult> RevealKeyAsync(RevealAccountKeyRequest request) =>
        authorizationProvider.IsNonSystemUserContext()
        && authorizationProvider.HasAccountContext(request.AccountId)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Execute,
            Account.SECRET_KEYS_RESOURCE_TYPE,
            request.AccountId
        )
            ? await inner.RevealKeyAsync(request)
            : new RevealAccountKeyResult(
                RevealAccountKeyResultCode.UnauthorizedError,
                $"Unauthorized to reveal keys of account {request.AccountId}"
            );
}
