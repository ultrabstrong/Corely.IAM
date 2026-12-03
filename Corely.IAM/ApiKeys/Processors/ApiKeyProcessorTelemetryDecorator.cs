using Corely.IAM.ApiKeys.Models;
using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Security.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.ApiKeys.Processors;

internal class ApiKeyProcessorTelemetryDecorator(
    IApiKeyProcessor inner,
    ILogger<ApiKeyProcessorTelemetryDecorator> logger
) : IApiKeyProcessor
{
    public async Task<CreateApiKeyResult> CreateApiKeyAsync(CreateApiKeyRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ApiKeyProcessor),
            request,
            () => inner.CreateApiKeyAsync(request)
        );

    public async Task<RotateApiKeySecretResult> RotateApiKeySecretAsync(
        RotateApiKeySecretRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ApiKeyProcessor),
            request,
            () => inner.RotateApiKeySecretAsync(request)
        );

    public async Task<ModifyResult> UpdateApiKeyAsync(UpdateApiKeyRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ApiKeyProcessor),
            request,
            () => inner.UpdateApiKeyAsync(request),
            logResult: true
        );

    public async Task<DeleteApiKeyResult> DeleteApiKeyAsync(
        Guid apiKeyId,
        AccountScope accountId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ApiKeyProcessor),
            new { apiKeyId, accountId },
            () => inner.DeleteApiKeyAsync(apiKeyId, accountId),
            logResult: true
        );

    public async Task<AssignRolesToApiKeyResult> AssignRolesToApiKeyAsync(
        AssignRolesToApiKeyRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ApiKeyProcessor),
            request,
            () => inner.AssignRolesToApiKeyAsync(request),
            logResult: true
        );

    public async Task<RemoveRolesFromApiKeyResult> RemoveRolesFromApiKeyAsync(
        RemoveRolesFromApiKeyRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ApiKeyProcessor),
            request,
            () => inner.RemoveRolesFromApiKeyAsync(request),
            logResult: true
        );

    public async Task<ListResult<ApiKey>> ListApiKeysAsync(
        ListApiKeysRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ApiKeyProcessor),
            request,
            () => inner.ListApiKeysAsync(request, authorizedResourceIds),
            logResult: true
        );

    public async Task<GetResult<ApiKey>> GetApiKeyByIdAsync(
        Guid apiKeyId,
        bool hydrate,
        AccountScope accountId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ApiKeyProcessor),
            new
            {
                apiKeyId,
                hydrate,
                accountId,
            },
            () => inner.GetApiKeyByIdAsync(apiKeyId, hydrate, accountId),
            logResult: true
        );
}
