using Corely.Common.Filtering;
using Corely.Common.Filtering.Ordering;
using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class RegistrationServiceTelemetryDecorator(
    IRegistrationService inner,
    ILogger<RegistrationServiceTelemetryDecorator> logger
) : IRegistrationService
{
    public async Task<RegisterUserResult> RegisterUserAsync(RegisterUserRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterUserAsync(request),
            logResult: true
        );

    public async Task<RegisterAccountResult> RegisterAccountAsync(RegisterAccountRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterAccountAsync(request),
            logResult: true
        );

    public async Task<RegisterGroupResult> RegisterGroupAsync(RegisterGroupRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterGroupAsync(request),
            logResult: true
        );

    public async Task<RegisterRoleResult> RegisterRoleAsync(RegisterRoleRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterRoleAsync(request),
            logResult: true
        );

    public async Task<RegisterPermissionResult> RegisterPermissionAsync(
        RegisterPermissionRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterPermissionAsync(request),
            logResult: true
        );

    public async Task<RegisterUserWithAccountResult> RegisterUserWithAccountAsync(
        RegisterUserWithAccountRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterUserWithAccountAsync(request),
            logResult: true
        );

    public async Task<RegisterUsersWithGroupResult> RegisterUsersWithGroupAsync(
        RegisterUsersWithGroupRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterUsersWithGroupAsync(request),
            logResult: true
        );

    public async Task<RegisterRolesWithGroupResult> RegisterRolesWithGroupAsync(
        RegisterRolesWithGroupRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterRolesWithGroupAsync(request),
            logResult: true
        );

    public async Task<RegisterApiKeyResult> RegisterApiKeyAsync(RegisterApiKeyRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterApiKeyAsync(request)
        );

    public async Task<RegisterRolesWithApiKeyResult> RegisterRolesWithApiKeyAsync(
        RegisterRolesWithApiKeyRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterRolesWithApiKeyAsync(request),
            logResult: true
        );

    public async Task<RegisterApiKeysWithGroupResult> RegisterApiKeysWithGroupAsync(
        RegisterApiKeysWithGroupRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterApiKeysWithGroupAsync(request),
            logResult: true
        );

    public async Task<RegisterRolesWithUserResult> RegisterRolesWithUserAsync(
        RegisterRolesWithUserRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterRolesWithUserAsync(request),
            logResult: true
        );

    public async Task<RegisterPermissionsWithRoleResult> RegisterPermissionsWithRoleAsync(
        RegisterPermissionsWithRoleRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.RegisterPermissionsWithRoleAsync(request),
            logResult: true
        );

    public async Task<RegisterPasswordResult> RegisterPasswordAsync(
        RegisterPasswordRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            () => inner.RegisterPasswordAsync(request),
            logResult: true
        );

    public async Task<StartPasskeyRegistrationResult> StartPasskeyRegistrationAsync(
        StartPasskeyRegistrationRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            request,
            () => inner.StartPasskeyRegistrationAsync(request),
            logResult: false
        );

    public async Task<RegisterPasskeyResult> RegisterPasskeyAsync(RegisterPasskeyRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RegistrationService),
            () => inner.RegisterPasskeyAsync(request),
            logResult: false
        );
}
