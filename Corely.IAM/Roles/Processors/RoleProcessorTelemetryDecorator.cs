using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Roles.Processors;

internal class RoleProcessorTelemetryDecorator(
    IRoleProcessor inner,
    ILogger<RoleProcessorTelemetryDecorator> logger
) : IRoleProcessor
{
    public async Task<CreateRoleResult> CreateRoleAsync(CreateRoleRequest createRoleRequest) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RoleProcessor),
            createRoleRequest,
            () => inner.CreateRoleAsync(createRoleRequest),
            logResult: true
        );

    public async Task<CreateDefaultSystemRolesResult> CreateDefaultSystemRolesAsync(
        Guid ownerAccountId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RoleProcessor),
            ownerAccountId,
            () => inner.CreateDefaultSystemRolesAsync(ownerAccountId),
            logResult: true
        );

    public async Task<GetRoleResult> GetRoleAsync(Guid roleId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RoleProcessor),
            roleId,
            () => inner.GetRoleAsync(roleId),
            logResult: true
        );

    public async Task<GetRoleResult> GetRoleAsync(string roleName, Guid ownerAccountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RoleProcessor),
            new { roleName, ownerAccountId },
            () => inner.GetRoleAsync(roleName, ownerAccountId),
            logResult: true
        );

    public async Task<ListResult<Role>> ListRolesAsync(
        ListRolesRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RoleProcessor),
            request,
            () => inner.ListRolesAsync(request, authorizedResourceIds),
            logResult: true
        );

    public async Task<GetResult<Role>> GetRoleByIdAsync(
        Guid roleId,
        bool hydrate,
        AccountScope accountId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RoleProcessor),
            new
            {
                roleId,
                hydrate,
                accountId,
            },
            () => inner.GetRoleByIdAsync(roleId, hydrate, accountId),
            logResult: true
        );

    public async Task<AssignPermissionsToRoleResult> AssignPermissionsToRoleAsync(
        AssignPermissionsToRoleRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RoleProcessor),
            request,
            () => inner.AssignPermissionsToRoleAsync(request),
            logResult: true
        );

    public async Task<RemovePermissionsFromRoleResult> RemovePermissionsFromRoleAsync(
        RemovePermissionsFromRoleRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RoleProcessor),
            request,
            () => inner.RemovePermissionsFromRoleAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> UpdateRoleAsync(UpdateRoleRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RoleProcessor),
            request,
            () => inner.UpdateRoleAsync(request),
            logResult: true
        );

    public async Task<DeleteRoleResult> DeleteRoleAsync(Guid roleId, AccountScope accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RoleProcessor),
            new { roleId, accountId },
            () => inner.DeleteRoleAsync(roleId, accountId),
            logResult: true
        );
}
