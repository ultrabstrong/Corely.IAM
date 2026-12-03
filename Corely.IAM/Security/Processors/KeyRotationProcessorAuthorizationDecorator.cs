using Corely.IAM.Accounts.Models;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.Security.Processors;

internal class KeyRotationProcessorAuthorizationDecorator(
    IKeyRotationProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IKeyRotationProcessor
{
    public async Task<ModifyResult> RotateAccountKeyAsync(RotateAccountKeyRequest request) =>
        authorizationProvider.HasAccountContext(request.AccountId)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Update,
            Account.RESOURCE_TYPE,
            request.AccountId
        )
            ? await inner.RotateAccountKeyAsync(request)
            : new ModifyResult(
                ModifyResultCode.UnauthorizedError,
                $"Unauthorized to rotate keys for account {request.AccountId}"
            );

    public async Task<CompromiseAccountKeyResult> RotateCompromisedAccountKeyAsync(
        RotateCompromisedAccountKeyRequest request
    ) =>
        await MayCompromiseKeysOfAsync(request.AccountId)
            ? await inner.RotateCompromisedAccountKeyAsync(request)
            : Refused(request.AccountId);

    public async Task<CompromiseAccountKeyResult> MarkAccountKeyCompromisedAsync(
        MarkAccountKeyCompromisedRequest request
    ) =>
        await MayCompromiseKeysOfAsync(request.AccountId)
            ? await inner.MarkAccountKeyCompromisedAsync(request)
            : Refused(request.AccountId);

    private async Task<bool> MayCompromiseKeysOfAsync(Guid accountId) =>
        authorizationProvider.IsNonSystemUserContext()
        && authorizationProvider.HasAccountContext(accountId)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Update,
            Account.RESOURCE_TYPE,
            accountId
        );

    private static CompromiseAccountKeyResult Refused(Guid accountId) =>
        new(
            CompromiseAccountKeyResultCode.UnauthorizedError,
            $"Unauthorized to mark keys of account {accountId} compromised"
        );

    public async Task<ModifyResult> RotateCurrentUserKeyAsync(KeyType keyType) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.RotateCurrentUserKeyAsync(keyType)
            : new ModifyResult(
                ModifyResultCode.UnauthorizedError,
                "Unauthorized to rotate user keys"
            );
}
