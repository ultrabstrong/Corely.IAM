using Corely.IAM.Accounts.Models;
using Corely.IAM.ApiKeys.Models;
using Corely.IAM.Groups.Models;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

internal class ModificationServiceAuthorizationDecorator(
    IModificationService inner,
    IAuthorizationProvider authorizationProvider
) : IModificationService
{
    public Task<ModifyResult> ModifyAccountAsync(UpdateAccountRequest request) =>
        inner.ModifyAccountAsync(request);

    public Task<ModifyResult> ModifyUserAsync(UpdateUserRequest request) =>
        inner.ModifyUserAsync(request);

    public Task<ModifyResult> ModifyGroupAsync(UpdateGroupRequest request) =>
        inner.ModifyGroupAsync(request);

    public Task<ModifyResult> ModifyRoleAsync(UpdateRoleRequest request) =>
        inner.ModifyRoleAsync(request);

    public Task<ModifyResult> ModifyPermissionAsync(UpdatePermissionRequest request) =>
        inner.ModifyPermissionAsync(request);

    public Task<ModifyResult> ModifyApiKeyAsync(UpdateApiKeyRequest request) =>
        inner.ModifyApiKeyAsync(request);

    public Task<RotateApiKeySecretResult> RotateApiKeySecretAsync(
        RotateApiKeySecretRequest request
    ) => inner.RotateApiKeySecretAsync(request);

    public Task<ModifyResult> RotateAccountKeyAsync(RotateAccountKeyRequest request) =>
        inner.RotateAccountKeyAsync(request);

    public Task<CompromiseAccountKeyResult> RotateCompromisedAccountKeyAsync(
        RotateCompromisedAccountKeyRequest request
    ) => inner.RotateCompromisedAccountKeyAsync(request);

    public Task<CompromiseAccountKeyResult> MarkAccountKeyCompromisedAsync(
        MarkAccountKeyCompromisedRequest request
    ) => inner.MarkAccountKeyCompromisedAsync(request);

    public Task<ModifyResult> RotateCurrentUserKeyAsync(KeyType keyType) =>
        inner.RotateCurrentUserKeyAsync(keyType);

    public async Task<ModifyPasswordResult> ModifyPasswordAsync(ModifyPasswordRequest request) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.ModifyPasswordAsync(request)
            : new ModifyPasswordResult(ModifyPasswordResultCode.UnauthorizedError, "Unauthorized");

    public async Task<ModifyResult> ModifyPasskeyAsync(UpdatePasskeyRequest request) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.ModifyPasskeyAsync(request)
            : new ModifyResult(ModifyResultCode.UnauthorizedError, "Unauthorized");
}
