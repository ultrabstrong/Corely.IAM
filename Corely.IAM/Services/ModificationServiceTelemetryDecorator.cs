using Corely.Common.Extensions;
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
    private readonly IModificationService _inner = inner.ThrowIfNull(nameof(inner));
    private readonly ILogger<ModificationServiceTelemetryDecorator> _logger = logger.ThrowIfNull(
        nameof(logger)
    );

    public async Task<ModifyResult> ModifyAccountAsync(UpdateAccountRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => _inner.ModifyAccountAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> ModifyUserAsync(UpdateUserRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => _inner.ModifyUserAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> ModifyGroupAsync(UpdateGroupRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => _inner.ModifyGroupAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> ModifyRoleAsync(UpdateRoleRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => _inner.ModifyRoleAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> ModifyPermissionAsync(UpdatePermissionRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => _inner.ModifyPermissionAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> ModifyApiKeyAsync(UpdateApiKeyRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => _inner.ModifyApiKeyAsync(request),
            logResult: true
        );

    public async Task<RotateApiKeySecretResult> RotateApiKeySecretAsync(
        RotateApiKeySecretRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => _inner.RotateApiKeySecretAsync(request)
        );

    public async Task<ModifyResult> RotateAccountKeyAsync(RotateAccountKeyRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => _inner.RotateAccountKeyAsync(request),
            logResult: true
        );

    public async Task<CompromiseAccountKeyResult> RotateCompromisedAccountKeyAsync(
        RotateCompromisedAccountKeyRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            new { request.AccountId, request.KeyType },
            () => _inner.RotateCompromisedAccountKeyAsync(request),
            logResult: true
        );

    public async Task<CompromiseAccountKeyResult> MarkAccountKeyCompromisedAsync(
        MarkAccountKeyCompromisedRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            new
            {
                request.AccountId,
                request.KeyType,
                request.Version,
            },
            () => _inner.MarkAccountKeyCompromisedAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> RotateCurrentUserKeyAsync(KeyType keyType) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            keyType,
            () => _inner.RotateCurrentUserKeyAsync(keyType),
            logResult: true
        );

    public async Task<ModifyPasswordResult> ModifyPasswordAsync(ModifyPasswordRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            () => _inner.ModifyPasswordAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> ModifyPasskeyAsync(UpdatePasskeyRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(ModificationService),
            request,
            () => _inner.ModifyPasskeyAsync(request),
            logResult: true
        );
}
