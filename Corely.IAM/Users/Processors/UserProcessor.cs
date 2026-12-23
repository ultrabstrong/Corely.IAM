using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Accounts.Mappers;
using Corely.IAM.EmailVerifications.Entities;
using Corely.IAM.EmailVerifications.Models.Extensions;
using Corely.IAM.EmailVerifications.Processors;
using Corely.IAM.EmailVerifications.Providers;
using Corely.IAM.Groups.Mappers;
using Corely.IAM.Models;
using Corely.IAM.Roles.Entities;
using Corely.IAM.Roles.Mappers;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Models.Extensions;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Mappers;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Providers;
using Corely.IAM.Validators;
using Corely.Security.Encryption.Factories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Users.Processors;

internal class UserProcessor(
    IRepo<UserEntity> userRepo,
    IReadonlyRepo<RoleEntity> roleRepo,
    IUserOwnershipProcessor userOwnershipProcessor,
    ISecurityProvider securityProcessor,
    IValidationProvider validationProvider,
    IUserContextProvider userContextProvider,
    IRepo<EmailVerificationEntity> emailVerificationRepo,
    IReauthenticationProvider reauthenticationProvider,
    IEmailVerificationProcessor emailVerificationProcessor,
    EmailVerificationRequirement emailVerificationRequirement,
    TimeProvider timeProvider,
    ILogger<UserProcessor> logger
) : IUserProcessor
{
    public async Task<CreateUserResult> CreateUserAsync(CreateUserRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var user = request.ToUser();
        var validation = validationProvider.ValidateAndLog(user);
        if (!validation.IsValid)
        {
            return new CreateUserResult(
                CreateUserResultCode.ValidationError,
                validation.Message,
                Guid.Empty
            );
        }

        var existingUser = await userRepo.GetAsync(u =>
            u.Username == request.Username || u.Email == request.Email
        );

        if (existingUser != null)
        {
            bool usernameExists = existingUser.Username == request.Username;
            bool emailExists = existingUser.Email == request.Email;

            if (usernameExists)
                logger.LogWarning(
                    "User already exists with Username {ExistingUsername}",
                    existingUser.Username
                );
            if (emailExists)
                logger.LogWarning(
                    "User already exists with Email {ExistingEmail}",
                    existingUser.Email
                );

            string usernameExistsMessage = usernameExists
                ? $"Username {request.Username} already exists."
                : string.Empty;
            string emailExistsMessage = emailExists
                ? $"Email {request.Email} already exists."
                : string.Empty;

            return new CreateUserResult(
                CreateUserResultCode.UserExistsError,
                $"{usernameExistsMessage} {emailExistsMessage}".Trim(),
                Guid.Empty
            );
        }

        user.SymmetricKeys = [securityProcessor.GetSymmetricEncryptionKeyEncryptedWithSystemKey()];
        user.AsymmetricKeys =
        [
            securityProcessor.GetAsymmetricEncryptionKeyEncryptedWithSystemKey(),
            securityProcessor.GetAsymmetricSignatureKeyEncryptedWithSystemKey(),
        ];

        var userEntity = user.ToEntity();
        userEntity.Id = Guid.CreateVersion7();
        var created = await userRepo.CreateAsync(userEntity);

        return new CreateUserResult(CreateUserResultCode.Success, string.Empty, created.Id);
    }

    public async Task<GetUserResult> GetUserAsync(Guid userId)
    {
        var userEntity = await userRepo.GetAsync(u => u.Id == userId);

        if (userEntity == null)
        {
            logger.LogInformation("User with Id {UserId} not found", userId);
            return new GetUserResult(
                GetUserResultCode.UserNotFoundError,
                $"User with Id {userId} not found",
                null
            );
        }

        return new GetUserResult(GetUserResultCode.Success, string.Empty, userEntity.ToModel());
    }

    public async Task<ModifyResult> UpdateUserAsync(UpdateUserRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var validation = validationProvider.ValidateAndLog(request);
        if (!validation.IsValid)
        {
            return new ModifyResult(ModifyResultCode.ValidationError, validation.Message);
        }

        var entity = await userRepo.GetAsync(u => u.Id == request.UserId);
        if (entity == null)
        {
            logger.LogWarning("User with Id {UserId} not found", request.UserId);
            return new ModifyResult(
                ModifyResultCode.NotFoundError,
                $"User with Id {request.UserId} not found"
            );
        }

        var collision = await userRepo.GetAsync(u =>
            u.Id != request.UserId && (u.Username == request.Username || u.Email == request.Email)
        );

        if (collision != null)
        {
            if (collision.Username == request.Username)
            {
                logger.LogWarning("Username {Username} already exists", request.Username);
                return new ModifyResult(
                    ModifyResultCode.UsernameExistsError,
                    $"Username {request.Username} already exists"
                );
            }
            logger.LogWarning("Email {Email} already exists", request.Email);
            return new ModifyResult(
                ModifyResultCode.EmailExistsError,
                $"Email {request.Email} already exists"
            );
        }

        var emailChanged = !string.Equals(
            entity.Email,
            request.Email,
            StringComparison.OrdinalIgnoreCase
        );
        if (emailChanged)
        {
            var proof = await reauthenticationProvider.VerifyAccountKeyProofAsync(
                entity.Id,
                request.Proof ?? new AccountKeyProof(null, null)
            );
            if (proof.ResultCode != ReauthenticationResultCode.Success)
                return new ModifyResult(proof.ResultCode.ToModifyResultCode(), proof.Message);

            if (entity.EmailVerifiedUtc != null && emailVerificationRequirement.Sender != null)
                return await RequestEmailChangeAsync(entity, request);
        }

        entity.Username = request.Username;
        entity.Email = request.Email;
        if (emailChanged)
            entity.EmailVerifiedUtc = null;
        await userRepo.UpdateAsync(entity);

        if (emailChanged)
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            await emailVerificationRepo.ExecuteUpdateAsync(
                v => v.UserId == entity.Id && v.CompletedUtc == null && v.InvalidatedUtc == null,
                s => s.SetProperty(v => v.InvalidatedUtc, utcNow)
            );
        }
        return new ModifyResult(ModifyResultCode.Success, string.Empty);
    }

    private async Task<ModifyResult> RequestEmailChangeAsync(
        UserEntity entity,
        UpdateUserRequest request
    )
    {
        var requested = await emailVerificationProcessor.RequestEmailChangeAsync(
            entity.Id,
            request.Email
        );
        var result = requested.ToModifyResult();
        if (
            result.ResultCode == ModifyResultCode.EmailConfirmationPending
            && entity.Username != request.Username
        )
        {
            entity.Username = request.Username;
            await userRepo.UpdateAsync(entity);
        }
        return result;
    }

    public async Task<GetAsymmetricKeyResult> GetAsymmetricSignatureVerificationKeyAsync(
        Guid userId
    )
    {
        var userEntity = await userRepo.GetAsync(
            u => u.Id == userId,
            include: q => q.Include(u => u.AsymmetricKeys)
        );

        if (userEntity == null)
        {
            logger.LogInformation("User with Id {UserId} not found", userId);
            return new GetAsymmetricKeyResult(
                GetAsymmetricKeyResultCode.UserNotFoundError,
                $"User with Id {userId} not found",
                null
            );
        }

        var signatureKey = userEntity.SignatureKey();
        if (signatureKey == null)
        {
            logger.LogWarning(
                "User with Id {UserId} does not have an asymmetric signature key",
                userId
            );
            return new GetAsymmetricKeyResult(
                GetAsymmetricKeyResultCode.KeyNotFoundError,
                $"User with Id {userId} does not have an asymmetric signature key",
                null
            );
        }

        return new GetAsymmetricKeyResult(
            GetAsymmetricKeyResultCode.Success,
            string.Empty,
            signatureKey.PublicKey
        );
    }

    public async Task<GetResult<UserEntity>> GetCurrentUserKeysAsync()
    {
        var userId =
            userContextProvider.GetUserContext()?.User?.Id
            ?? throw new InvalidOperationException(
                "A non-system user context is required to get current user keys."
            );
        var userEntity = await userRepo.GetAsync(
            u => u.Id == userId,
            include: q => q.Include(u => u.SymmetricKeys).Include(u => u.AsymmetricKeys)
        );

        if (userEntity == null)
        {
            logger.LogInformation("User with Id {UserId} not found", userId);
            return new GetResult<UserEntity>(
                RetrieveResultCode.NotFoundError,
                $"User with Id {userId} not found",
                null
            );
        }

        return new GetResult<UserEntity>(RetrieveResultCode.Success, string.Empty, userEntity);
    }

    public async Task<AssignRolesToUserResult> AssignRolesToUserAsync(
        AssignRolesToUserRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var userEntity = await userRepo.GetAsync(
            u => u.Id == request.UserId,
            include: q => q.Include(u => u.Accounts)
        );
        if (userEntity == null)
        {
            logger.LogWarning("User with Id {UserId} not found", request.UserId);
            return new AssignRolesToUserResult(
                AssignRolesToUserResultCode.UserNotFoundError,
                $"User with Id {request.UserId} not found",
                0,
                request.RoleIds
            );
        }
        var accountIds = userEntity.Accounts?.Select(a => a.Id).ToList() ?? [];
        var roleEntities = await roleRepo.ListAsync(r =>
            request.RoleIds.Contains(r.Id)
            && !r.Users!.Any(u => u.Id == request.UserId)
            && accountIds.Contains(r.AccountId)
            && (request.AccountId.IsAny || r.AccountId == request.AccountId.Id)
        );

        if (roleEntities.Count == 0)
        {
            logger.LogWarning(
                "All role ids are invalid (not found, already assigned to user, or from different account) : {@InvalidRoleIds}",
                request.RoleIds
            );
            return new AssignRolesToUserResult(
                AssignRolesToUserResultCode.InvalidRoleIdsError,
                "All role ids are invalid (not found, already assigned to user, or from different account)",
                0,
                request.RoleIds
            );
        }

        userEntity.Roles ??= [];
        foreach (var role in roleEntities)
        {
            userEntity.Roles.Add(role);
        }

        await userRepo.UpdateAsync(userEntity);

        var invalidRoleIds = request.RoleIds.Except(roleEntities.Select(r => r.Id)).ToList();
        if (invalidRoleIds.Count > 0)
        {
            logger.LogInformation(
                "Some role ids are invalid (not found, already assigned to user, or from different account) : {@InvalidRoleIds}",
                invalidRoleIds
            );
            return new AssignRolesToUserResult(
                AssignRolesToUserResultCode.PartialSuccess,
                "Some role ids are invalid (not found, already assigned to user, or from different account)",
                roleEntities.Count,
                invalidRoleIds
            );
        }

        return new AssignRolesToUserResult(
            AssignRolesToUserResultCode.Success,
            string.Empty,
            roleEntities.Count,
            invalidRoleIds
        );
    }

    public Task<AssignRolesToUserResult> AssignOwnerRolesToUserAsync(
        Guid roleId,
        Guid userId,
        Guid accountId
    ) => AssignRolesToUserAsync(new([roleId], userId, accountId));

    public async Task<RemoveRolesFromUserResult> RemoveRolesFromUserAsync(
        RemoveRolesFromUserRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var userEntity = await userRepo.GetAsync(
            u => u.Id == request.UserId,
            include: q => q.Include(u => u.Roles).Include(u => u.Accounts)
        );

        if (userEntity == null)
        {
            logger.LogWarning("User with Id {UserId} not found", request.UserId);
            return new RemoveRolesFromUserResult(
                RemoveRolesFromUserResultCode.UserNotFoundError,
                $"User with Id {request.UserId} not found",
                0,
                request.RoleIds
            );
        }

        var rolesToRemove =
            userEntity
                .Roles?.Where(r =>
                    request.RoleIds.Contains(r.Id)
                    && (request.AccountId.IsAny || r.AccountId == request.AccountId.Id)
                )
                .ToList()
            ?? [];

        if (rolesToRemove.Count == 0)
        {
            logger.LogWarning(
                "All role ids are invalid (not found or not assigned to user) : {@InvalidRoleIds}",
                request.RoleIds
            );
            return new RemoveRolesFromUserResult(
                RemoveRolesFromUserResultCode.InvalidRoleIdsError,
                "All role ids are invalid (not found or not assigned to user)",
                0,
                request.RoleIds
            );
        }

        var blockedOwnerRoleIds = new List<Guid>();
        var ownerRoles = rolesToRemove
            .Where(r => r.Name == Role.OWNER_ROLE_NAME && r.IsSystemDefined)
            .ToList();

        if (ownerRoles.Count > 0)
        {
            foreach (var ownerRole in ownerRoles)
            {
                var soleOwnerResult = await userOwnershipProcessor.IsSoleOwnerOfAccountAsync(
                    request.UserId,
                    ownerRole.AccountId
                );

                if (soleOwnerResult.IsSoleOwner && soleOwnerResult.HasSingleOwnershipSource)
                {
                    blockedOwnerRoleIds.Add(ownerRole.Id);
                    logger.LogWarning(
                        "Cannot remove owner role {RoleId} from user {UserId} - user is sole owner of account {AccountId} with no ownership elsewhere",
                        ownerRole.Id,
                        request.UserId,
                        ownerRole.AccountId
                    );
                }
            }

            if (blockedOwnerRoleIds.Count == rolesToRemove.Count)
            {
                return new RemoveRolesFromUserResult(
                    RemoveRolesFromUserResultCode.UserIsSoleOwnerError,
                    "Cannot remove owner role(s) from user - user is the sole owner of the account(s) with no ownership elsewhere.",
                    0,
                    [],
                    blockedOwnerRoleIds
                );
            }

            rolesToRemove = [.. rolesToRemove.Where(r => !blockedOwnerRoleIds.Contains(r.Id))];
        }

        foreach (var role in rolesToRemove)
        {
            userEntity.Roles!.Remove(role);
        }

        if (rolesToRemove.Count > 0)
        {
            await userRepo.UpdateAsync(userEntity);
        }

        var invalidRoleIds = request
            .RoleIds.Except(rolesToRemove.Select(r => r.Id))
            .Except(blockedOwnerRoleIds)
            .ToList();

        if (blockedOwnerRoleIds.Count > 0 || invalidRoleIds.Count > 0)
        {
            logger.LogInformation(
                "Some roles were not removed: invalid {@InvalidRoleIds}, blocked owner {@BlockedOwnerRoleIds}",
                invalidRoleIds,
                blockedOwnerRoleIds
            );
            return new RemoveRolesFromUserResult(
                RemoveRolesFromUserResultCode.PartialSuccess,
                blockedOwnerRoleIds.Count > 0
                    ? "Some roles could not be removed (invalid or user is sole owner)"
                    : "Some role ids are invalid (not found or not assigned to user)",
                rolesToRemove.Count,
                invalidRoleIds,
                blockedOwnerRoleIds
            );
        }

        return new RemoveRolesFromUserResult(
            RemoveRolesFromUserResultCode.Success,
            string.Empty,
            rolesToRemove.Count,
            []
        );
    }

    public async Task<DeleteUserResult> DeleteUserAsync(Guid userId)
    {
        var userEntity = await userRepo.GetAsync(
            u => u.Id == userId,
            include: q => q.Include(u => u.Accounts).Include(u => u.Groups).Include(u => u.Roles)
        );

        if (userEntity == null)
        {
            logger.LogWarning("User with Id {UserId} not found", userId);
            return new DeleteUserResult(
                DeleteUserResultCode.UserNotFoundError,
                $"User with Id {userId} not found"
            );
        }

        if (userEntity.Accounts != null)
        {
            foreach (var account in userEntity.Accounts.ToList())
            {
                var soleOwnerResult = await userOwnershipProcessor.IsSoleOwnerOfAccountAsync(
                    userId,
                    account.Id
                );
                if (soleOwnerResult.IsSoleOwner)
                {
                    logger.LogWarning(
                        "User with Id {UserId} is the sole owner of account {AccountId} and cannot be deleted",
                        userId,
                        account.Id
                    );
                    return new DeleteUserResult(
                        DeleteUserResultCode.UserIsSoleAccountOwnerError,
                        $"User is the sole owner of account '{account.AccountName}' (Id: {account.Id}) and cannot be deleted"
                    );
                }
            }
        }

        userEntity.Accounts?.Clear();
        userEntity.Groups?.Clear();
        userEntity.Roles?.Clear();

        await userRepo.DeleteAsync(userEntity);

        logger.LogInformation("User with Id {UserId} deleted", userId);
        return new DeleteUserResult(DeleteUserResultCode.Success, string.Empty);
    }

    public async Task<ListResult<User>> ListUsersAsync(
        ListUsersRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    )
    {
        return await ListQueryHelper.ExecuteListAsync(
            userRepo,
            u => u.Accounts!.Any(a => a.Id == request.AccountId),
            request.Filter,
            request.Order,
            request.Skip,
            request.Take,
            e => new User
            {
                Id = e.Id,
                Username = e.Username,
                Email = e.Email,
                LockedUtc = e.LockedUtc,
                CreatedUtc = e.CreatedUtc,
                ModifiedUtc = e.ModifiedUtc,
            },
            authorizedResourceIds
        );
    }

    public async Task<GetResult<User>> GetUserByIdAsync(
        Guid userId,
        bool hydrate,
        AccountScope accountId
    )
    {
        UserEntity? userEntity;
        var isOwnUser = userContextProvider.GetUserContext()?.User?.Id == userId;

        Guid? currentAccountId =
            !accountId.IsAny ? accountId.Id
            : hydrate ? userContextProvider.GetUserContext()?.CurrentAccount?.Id
            : null;

        if (hydrate)
        {
            userEntity = await userRepo.GetAsync(
                u =>
                    u.Id == userId
                    && (isOwnUser || accountId.IsAny || u.Accounts!.Any(a => a.Id == accountId.Id)),
                include: currentAccountId == null
                    ? q => q.Include(u => u.Accounts).Include(u => u.Groups).Include(u => u.Roles)
                    : q =>
                        q.Include(u => u.Accounts)
                            .Include(u => u.Groups!.Where(g => g.AccountId == currentAccountId))
                            .Include(u => u.Roles!.Where(r => r.AccountId == currentAccountId))
            );
        }
        else
        {
            userEntity = await userRepo.GetAsync(u =>
                u.Id == userId
                && (isOwnUser || accountId.IsAny || u.Accounts!.Any(a => a.Id == accountId.Id))
            );
        }

        if (userEntity == null)
        {
            logger.LogInformation("User with Id {UserId} not found", userId);
            return new GetResult<User>(
                RetrieveResultCode.NotFoundError,
                $"User with Id {userId} not found",
                null
            );
        }

        var user = userEntity.ToModel();

        if (hydrate)
        {
            user.Accounts = userEntity.Accounts?.Select(a => a.ToChildRef()).ToList();
            user.Groups = userEntity
                .Groups?.Where(g => currentAccountId == null || g.AccountId == currentAccountId)
                .Select(g => g.ToChildRef())
                .ToList();
            user.Roles = userEntity
                .Roles?.Where(r => currentAccountId == null || r.AccountId == currentAccountId)
                .Select(r => r.ToChildRef())
                .ToList();
        }

        return new GetResult<User>(RetrieveResultCode.Success, string.Empty, user);
    }
}
