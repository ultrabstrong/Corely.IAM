using Corely.IAM.Accounts.Models;
using Corely.IAM.Extensions;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Accounts.Processors;

internal class AccountClosureProcessorTelemetryDecorator(
    IAccountClosureProcessor inner,
    ILogger<AccountClosureProcessorTelemetryDecorator> logger
) : IAccountClosureProcessor
{
    public async Task<CloseAccountResult> RemoveAccountAccessAsync(Guid accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountClosureProcessor),
            accountId,
            () => inner.RemoveAccountAccessAsync(accountId),
            logResult: true
        );

    public async Task<CloseAccountResult> PurgeAccountDataAsync(Guid accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountClosureProcessor),
            accountId,
            () => inner.PurgeAccountDataAsync(accountId),
            logResult: true
        );
}
