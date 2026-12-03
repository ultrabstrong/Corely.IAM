using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Security.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Permissions.Processors;

internal class PermissionProcessorTelemetryDecorator(
    IPermissionProcessor inner,
    ILogger<PermissionProcessorTelemetryDecorator> logger
) : IPermissionProcessor
{
    public async Task<CreatePermissionResult> CreatePermissionAsync(
        CreatePermissionRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PermissionProcessor),
            request,
            () => inner.CreatePermissionAsync(request),
            logResult: true
        );

    public async Task CreateDefaultSystemPermissionsAsync(Guid accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PermissionProcessor),
            accountId,
            () => inner.CreateDefaultSystemPermissionsAsync(accountId)
        );

    public async Task<int> CreateMissingOwnerDefaultsAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PermissionProcessor),
            () => inner.CreateMissingOwnerDefaultsAsync(),
            logResult: true
        );

    public async Task<ListResult<Permission>> ListPermissionsAsync(
        ListPermissionsRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PermissionProcessor),
            request,
            () => inner.ListPermissionsAsync(request, authorizedResourceIds),
            logResult: true
        );

    public async Task<GetResult<Permission>> GetPermissionByIdAsync(
        Guid permissionId,
        bool hydrate,
        AccountScope accountId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PermissionProcessor),
            new
            {
                permissionId,
                hydrate,
                accountId,
            },
            () => inner.GetPermissionByIdAsync(permissionId, hydrate, accountId),
            logResult: true
        );

    public async Task<ModifyResult> UpdatePermissionAsync(UpdatePermissionRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PermissionProcessor),
            request,
            () => inner.UpdatePermissionAsync(request),
            logResult: true
        );

    public async Task<DeletePermissionResult> DeletePermissionAsync(
        Guid permissionId,
        AccountScope accountId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PermissionProcessor),
            new { permissionId, accountId },
            () => inner.DeletePermissionAsync(permissionId, accountId),
            logResult: true
        );

    public async Task<List<EffectivePermission>> GetEffectivePermissionsForUserAsync(
        string resourceType,
        Guid resourceId,
        Guid userId,
        Guid accountId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PermissionProcessor),
            new
            {
                resourceType,
                resourceId,
                userId,
                accountId,
            },
            () =>
                inner.GetEffectivePermissionsForUserAsync(
                    resourceType,
                    resourceId,
                    userId,
                    accountId
                ),
            logResult: true
        );
}
