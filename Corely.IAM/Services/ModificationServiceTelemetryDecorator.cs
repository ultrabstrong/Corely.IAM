using Corely.IAM.Accounts.Models;
using Corely.IAM.ApiKeys.Models;
using Corely.IAM.Extensions;
using Corely.IAM.Groups.Models;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Users.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class ModificationServiceTelemetryDecorator(
    IModificationService inner,
    ILogger<ModificationServiceTelemetryDecorator> logger
) : IModificationService
{
    public async Task<ModifyResult> ModifyAccountAsync(UpdateAccountRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => inner.ModifyAccountAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> ModifyUserAsync(UpdateUserRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => inner.ModifyUserAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> ModifyGroupAsync(UpdateGroupRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => inner.ModifyGroupAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> ModifyRoleAsync(UpdateRoleRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => inner.ModifyRoleAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> ModifyPermissionAsync(UpdatePermissionRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => inner.ModifyPermissionAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> ModifyApiKeyAsync(UpdateApiKeyRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => inner.ModifyApiKeyAsync(request),
            logResult: true
        );

    public async Task<RotateApiKeySecretResult> RotateApiKeySecretAsync(
        RotateApiKeySecretRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => inner.RotateApiKeySecretAsync(request)
        );

    public async Task<ModifyResult> RotateAccountKeyAsync(RotateAccountKeyRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => inner.RotateAccountKeyAsync(request),
            logResult: true
        );

    public async Task<CompromiseAccountKeyResult> RotateCompromisedAccountKeyAsync(
        RotateCompromisedAccountKeyRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            new { request.AccountId, request.KeyType },
            () => inner.RotateCompromisedAccountKeyAsync(request),
            logResult: true
        );

    public async Task<CompromiseAccountKeyResult> MarkAccountKeyCompromisedAsync(
        MarkAccountKeyCompromisedRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            new
            {
                request.AccountId,
                request.KeyType,
                request.Version,
            },
            () => inner.MarkAccountKeyCompromisedAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> RotateCurrentUserKeyAsync(KeyType keyType) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            keyType,
            () => inner.RotateCurrentUserKeyAsync(keyType),
            logResult: true
        );

    public async Task<ModifyPasswordResult> ModifyPasswordAsync(ModifyPasswordRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            () => inner.ModifyPasswordAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> ModifyPasskeyAsync(UpdatePasskeyRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => inner.ModifyPasskeyAsync(request),
            logResult: true
        );
}
