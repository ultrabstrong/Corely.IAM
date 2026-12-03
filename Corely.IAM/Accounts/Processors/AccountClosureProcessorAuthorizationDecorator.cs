using Corely.IAM.Accounts.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.Accounts.Processors;

internal class AccountClosureProcessorAuthorizationDecorator(
    IAccountClosureProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IAccountClosureProcessor
{
    public async Task<CloseAccountResult> RemoveAccountAccessAsync(Guid accountId) =>
        await MayDeleteAsync(accountId)
            ? await inner.RemoveAccountAccessAsync(accountId)
            : Unauthorized(accountId);

    public async Task<CloseAccountResult> PurgeAccountDataAsync(Guid accountId) =>
        await MayDeleteAsync(accountId)
            ? await inner.PurgeAccountDataAsync(accountId)
            : Unauthorized(accountId);

    private async Task<bool> MayDeleteAsync(Guid accountId) =>
        authorizationProvider.HasAccountContext(accountId)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Delete,
            Account.RESOURCE_TYPE,
            accountId
        );

    private static CloseAccountResult Unauthorized(Guid accountId) =>
        new(
            CloseAccountResultCode.UnauthorizedError,
            $"Unauthorized to delete account {accountId}"
        );
}
