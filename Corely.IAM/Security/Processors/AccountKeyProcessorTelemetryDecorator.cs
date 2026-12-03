using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Security.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Security.Processors;

internal class AccountKeyProcessorTelemetryDecorator(
    IAccountKeyProcessor inner,
    ILogger<AccountKeyProcessorTelemetryDecorator> logger
) : IAccountKeyProcessor
{
    public async Task<GetResult<AccountJsonWebKeySet>> GetJsonWebKeySetAsync(Guid accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountKeyProcessor),
            new { accountId },
            () => inner.GetJsonWebKeySetAsync(accountId)
        );

    public async Task<RevealAccountKeyResult> RevealKeyAsync(RevealAccountKeyRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AccountKeyProcessor),
            new { request.AccountId, request.KeyType },
            () => inner.RevealKeyAsync(request)
        );
}
