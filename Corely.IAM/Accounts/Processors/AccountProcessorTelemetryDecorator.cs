using Corely.IAM.Accounts.Entities;
using Corely.IAM.Accounts.Models;
using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Accounts.Processors;

internal class AccountProcessorTelemetryDecorator(
    IAccountProcessor inner,
    ILogger<AccountProcessorTelemetryDecorator> logger
) : IAccountProcessor
{
    public async Task<CreateAccountResult> CreateAccountAsync(CreateAccountRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountProcessor),
            request,
            () => inner.CreateAccountAsync(request),
            logResult: true
        );

    public async Task<GetAccountResult> GetAccountAsync(Guid accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountProcessor),
            accountId,
            () => inner.GetAccountAsync(accountId),
            logResult: true
        );

    public async Task<ModifyResult> UpdateAccountAsync(UpdateAccountRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountProcessor),
            request,
            () => inner.UpdateAccountAsync(request),
            logResult: true
        );

    public async Task<DeleteAccountResult> DeleteAccountAsync(Guid accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountProcessor),
            accountId,
            () => inner.DeleteAccountAsync(accountId),
            logResult: true
        );

    public async Task<AddUserToAccountResult> AddUserToAccountAsync(
        AddUserToAccountRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountProcessor),
            request,
            () => inner.AddUserToAccountAsync(request),
            logResult: true
        );

    public async Task<AddUserToAccountResult> AddUserToAccountForInvitationAsync(
        AddUserToAccountRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountProcessor),
            request,
            () => inner.AddUserToAccountForInvitationAsync(request),
            logResult: true
        );

    public async Task<RemoveUserFromAccountResult> RemoveUserFromAccountAsync(
        RemoveUserFromAccountRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountProcessor),
            request,
            () => inner.RemoveUserFromAccountAsync(request),
            logResult: true
        );

    public async Task<ListResult<Account>> ListAccountsAsync(
        ListAccountsRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountProcessor),
            request,
            () => inner.ListAccountsAsync(request, authorizedResourceIds),
            logResult: true
        );

    public async Task<GetResult<Account>> GetAccountByIdAsync(Guid accountId, bool hydrate) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountProcessor),
            accountId,
            () => inner.GetAccountByIdAsync(accountId, hydrate),
            logResult: true
        );

    public async Task<GetResult<AccountEntity>> GetAccountKeysAsync(Guid accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountProcessor),
            accountId,
            () => inner.GetAccountKeysAsync(accountId),
            logResult: true
        );
}
