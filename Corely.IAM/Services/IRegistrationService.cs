using Corely.IAM.Models;

namespace Corely.IAM.Services;

public interface IRegistrationService
{
    Task<RegisterUserResult> RegisterUserAsync(RegisterUserRequest request);
    Task<RegisterAccountResult> RegisterAccountAsync(RegisterAccountRequest request);
    Task<RegisterGroupResult> RegisterGroupAsync(RegisterGroupRequest request);
    Task<RegisterRoleResult> RegisterRoleAsync(RegisterRoleRequest request);
    Task<RegisterPermissionResult> RegisterPermissionAsync(RegisterPermissionRequest request);
    Task<RegisterApiKeyResult> RegisterApiKeyAsync(RegisterApiKeyRequest request);
    Task<RegisterUserWithAccountResult> RegisterUserWithAccountAsync(
        RegisterUserWithAccountRequest request
    );
    Task<RegisterUsersWithGroupResult> RegisterUsersWithGroupAsync(
        RegisterUsersWithGroupRequest request
    );
    Task<RegisterRolesWithGroupResult> RegisterRolesWithGroupAsync(
        RegisterRolesWithGroupRequest request
    );
    Task<RegisterRolesWithUserResult> RegisterRolesWithUserAsync(
        RegisterRolesWithUserRequest request
    );
    Task<RegisterRolesWithApiKeyResult> RegisterRolesWithApiKeyAsync(
        RegisterRolesWithApiKeyRequest request
    );
    Task<RegisterApiKeysWithGroupResult> RegisterApiKeysWithGroupAsync(
        RegisterApiKeysWithGroupRequest request
    );
    Task<RegisterPermissionsWithRoleResult> RegisterPermissionsWithRoleAsync(
        RegisterPermissionsWithRoleRequest request
    );
    Task<RegisterPasswordResult> RegisterPasswordAsync(RegisterPasswordRequest request);
    Task<StartPasskeyRegistrationResult> StartPasskeyRegistrationAsync(
        StartPasskeyRegistrationRequest request
    );
    Task<RegisterPasskeyResult> RegisterPasskeyAsync(RegisterPasskeyRequest request);
}
