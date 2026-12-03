using Corely.Common.Filtering;
using Corely.Common.Filtering.Ordering;
using Corely.IAM.Groups.Models;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

internal class RegistrationServiceAuthorizationDecorator(
    IRegistrationService inner,
    IAuthorizationProvider authorizationProvider
) : IRegistrationService
{
    public Task<RegisterUserResult> RegisterUserAsync(RegisterUserRequest request) =>
        inner.RegisterUserAsync(request);

    public async Task<RegisterAccountResult> RegisterAccountAsync(RegisterAccountRequest request) =>
        await inner.RegisterAccountAsync(request);

    public async Task<RegisterGroupResult> RegisterGroupAsync(RegisterGroupRequest request) =>
        await inner.RegisterGroupAsync(request);

    public async Task<RegisterRoleResult> RegisterRoleAsync(RegisterRoleRequest request) =>
        await inner.RegisterRoleAsync(request);

    public async Task<RegisterPermissionResult> RegisterPermissionAsync(
        RegisterPermissionRequest request
    ) => await inner.RegisterPermissionAsync(request);

    public async Task<RegisterUserWithAccountResult> RegisterUserWithAccountAsync(
        RegisterUserWithAccountRequest request
    ) => await inner.RegisterUserWithAccountAsync(request);

    public async Task<RegisterUsersWithGroupResult> RegisterUsersWithGroupAsync(
        RegisterUsersWithGroupRequest request
    ) => await inner.RegisterUsersWithGroupAsync(request);

    public async Task<RegisterRolesWithGroupResult> RegisterRolesWithGroupAsync(
        RegisterRolesWithGroupRequest request
    ) => await inner.RegisterRolesWithGroupAsync(request);

    public async Task<RegisterRolesWithUserResult> RegisterRolesWithUserAsync(
        RegisterRolesWithUserRequest request
    ) => await inner.RegisterRolesWithUserAsync(request);

    public async Task<RegisterApiKeyResult> RegisterApiKeyAsync(RegisterApiKeyRequest request) =>
        await inner.RegisterApiKeyAsync(request);

    public async Task<RegisterRolesWithApiKeyResult> RegisterRolesWithApiKeyAsync(
        RegisterRolesWithApiKeyRequest request
    ) => await inner.RegisterRolesWithApiKeyAsync(request);

    public async Task<RegisterApiKeysWithGroupResult> RegisterApiKeysWithGroupAsync(
        RegisterApiKeysWithGroupRequest request
    ) => await inner.RegisterApiKeysWithGroupAsync(request);

    public async Task<RegisterPermissionsWithRoleResult> RegisterPermissionsWithRoleAsync(
        RegisterPermissionsWithRoleRequest request
    ) => await inner.RegisterPermissionsWithRoleAsync(request);

    public async Task<RegisterPasswordResult> RegisterPasswordAsync(
        RegisterPasswordRequest request
    ) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.RegisterPasswordAsync(request)
            : new RegisterPasswordResult(
                RegisterPasswordResultCode.UnauthorizedError,
                "Unauthorized"
            );

    public async Task<StartPasskeyRegistrationResult> StartPasskeyRegistrationAsync(
        StartPasskeyRegistrationRequest request
    ) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.StartPasskeyRegistrationAsync(request)
            : new StartPasskeyRegistrationResult(
                StartPasskeyRegistrationResultCode.UnauthorizedError,
                "Unauthorized",
                null
            );

    public async Task<RegisterPasskeyResult> RegisterPasskeyAsync(RegisterPasskeyRequest request) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.RegisterPasskeyAsync(request)
            : new RegisterPasskeyResult(
                RegisterPasskeyResultCode.UnauthorizedError,
                "Unauthorized",
                Guid.Empty,
                null
            );
}
