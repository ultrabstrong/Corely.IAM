using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class DeregistrationServiceTelemetryDecorator(
    IDeregistrationService inner,
    ILogger<DeregistrationServiceTelemetryDecorator> logger
) : IDeregistrationService
{
    public async Task<DeregisterUserResult> DeregisterUserAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            () => inner.DeregisterUserAsync(),
            logResult: true
        );

    public async Task<DeregisterAccountResult> DeregisterAccountAsync(
        DeregisterAccountRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            () => inner.DeregisterAccountAsync(request),
            logResult: true
        );

    public async Task<DeregisterAccountAccessResult> DeregisterAccountAccessAsync(
        DeregisterAccountAccessRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            request,
            () => inner.DeregisterAccountAccessAsync(request),
            logResult: true
        );

    public async Task<DeregisterGroupResult> DeregisterGroupAsync(DeregisterGroupRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            request,
            () => inner.DeregisterGroupAsync(request),
            logResult: true
        );

    public async Task<DeregisterRoleResult> DeregisterRoleAsync(DeregisterRoleRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            request,
            () => inner.DeregisterRoleAsync(request),
            logResult: true
        );

    public async Task<DeregisterPermissionResult> DeregisterPermissionAsync(
        DeregisterPermissionRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            request,
            () => inner.DeregisterPermissionAsync(request),
            logResult: true
        );

    public async Task<DeregisterUserFromAccountResult> DeregisterUserFromAccountAsync(
        DeregisterUserFromAccountRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            request,
            () => inner.DeregisterUserFromAccountAsync(request),
            logResult: true
        );

    public async Task<DeregisterUsersFromGroupResult> DeregisterUsersFromGroupAsync(
        DeregisterUsersFromGroupRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            request,
            () => inner.DeregisterUsersFromGroupAsync(request),
            logResult: true
        );

    public async Task<DeregisterRolesFromGroupResult> DeregisterRolesFromGroupAsync(
        DeregisterRolesFromGroupRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            request,
            () => inner.DeregisterRolesFromGroupAsync(request),
            logResult: true
        );

    public async Task<DeregisterApiKeyResult> DeregisterApiKeyAsync(
        DeregisterApiKeyRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            request,
            () => inner.DeregisterApiKeyAsync(request),
            logResult: true
        );

    public async Task<DeregisterRolesFromApiKeyResult> DeregisterRolesFromApiKeyAsync(
        DeregisterRolesFromApiKeyRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            request,
            () => inner.DeregisterRolesFromApiKeyAsync(request),
            logResult: true
        );

    public async Task<DeregisterApiKeysFromGroupResult> DeregisterApiKeysFromGroupAsync(
        DeregisterApiKeysFromGroupRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            request,
            () => inner.DeregisterApiKeysFromGroupAsync(request),
            logResult: true
        );

    public async Task<DeregisterRolesFromUserResult> DeregisterRolesFromUserAsync(
        DeregisterRolesFromUserRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            request,
            () => inner.DeregisterRolesFromUserAsync(request),
            logResult: true
        );

    public async Task<DeregisterPermissionsFromRoleResult> DeregisterPermissionsFromRoleAsync(
        DeregisterPermissionsFromRoleRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            request,
            () => inner.DeregisterPermissionsFromRoleAsync(request),
            logResult: true
        );

    public async Task<DeregisterBasicAuthResult> DeregisterBasicAuthAsync(
        DeregisterBasicAuthRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            () => inner.DeregisterBasicAuthAsync(request),
            logResult: true
        );

    public async Task<DeregisterPasskeyResult> DeregisterPasskeyAsync(
        DeregisterPasskeyRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(DeregistrationService),
            () => inner.DeregisterPasskeyAsync(request),
            logResult: true
        );
}
