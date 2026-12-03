using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Security.Models;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Users.Processors;

internal class UserProcessorTelemetryDecorator(
    IUserProcessor inner,
    ILogger<UserProcessorTelemetryDecorator> logger
) : IUserProcessor
{
    public async Task<CreateUserResult> CreateUserAsync(CreateUserRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(UserProcessor),
            request,
            () => inner.CreateUserAsync(request),
            logResult: true
        );

    public async Task<GetUserResult> GetUserAsync(Guid userId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(UserProcessor),
            userId,
            () => inner.GetUserAsync(userId),
            logResult: true
        );

    public async Task<ModifyResult> UpdateUserAsync(UpdateUserRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(UserProcessor),
            request,
            () => inner.UpdateUserAsync(request),
            logResult: true
        );

    public async Task<GetAsymmetricKeyResult> GetAsymmetricSignatureVerificationKeyAsync(
        Guid userId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(UserProcessor),
            userId,
            () => inner.GetAsymmetricSignatureVerificationKeyAsync(userId),
            logResult: true
        );

    public async Task<GetResult<UserEntity>> GetCurrentUserKeysAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(UserProcessor),
            new { },
            () => inner.GetCurrentUserKeysAsync(),
            logResult: true
        );

    public async Task<AssignRolesToUserResult> AssignRolesToUserAsync(
        AssignRolesToUserRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(UserProcessor),
            request,
            () => inner.AssignRolesToUserAsync(request),
            logResult: true
        );

    public async Task<AssignRolesToUserResult> AssignOwnerRolesToUserAsync(
        Guid roleId,
        Guid userId,
        Guid accountId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(UserProcessor),
            new
            {
                roleId,
                userId,
                accountId,
            },
            () => inner.AssignOwnerRolesToUserAsync(roleId, userId, accountId),
            logResult: true
        );

    public async Task<RemoveRolesFromUserResult> RemoveRolesFromUserAsync(
        RemoveRolesFromUserRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(UserProcessor),
            request,
            () => inner.RemoveRolesFromUserAsync(request),
            logResult: true
        );

    public async Task<DeleteUserResult> DeleteUserAsync(Guid userId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(UserProcessor),
            userId,
            () => inner.DeleteUserAsync(userId),
            logResult: true
        );

    public async Task<ListResult<User>> ListUsersAsync(
        ListUsersRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(UserProcessor),
            request,
            () => inner.ListUsersAsync(request, authorizedResourceIds),
            logResult: true
        );

    public async Task<GetResult<User>> GetUserByIdAsync(
        Guid userId,
        bool hydrate,
        AccountScope accountId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(UserProcessor),
            new
            {
                userId,
                hydrate,
                accountId,
            },
            () => inner.GetUserByIdAsync(userId, hydrate, accountId),
            logResult: true
        );
}
