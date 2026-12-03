using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Accounts.Entities;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Entities;
using Corely.IAM.Permissions.Mappers;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Permissions.Providers;
using Corely.IAM.Roles.Entities;
using Corely.IAM.Roles.Mappers;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Models;
using Corely.IAM.Users.Providers;
using Corely.IAM.Validators;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Permissions.Processors;

internal class PermissionProcessor(
    IRepo<PermissionEntity> permissionRepo,
    IRepo<RoleEntity> roleRepo,
    IReadonlyRepo<AccountEntity> accountRepo,
    IResourceTypeRegistry resourceTypeRegistry,
    IValidationProvider validationProvider,
    ILogger<PermissionProcessor> logger
) : IPermissionProcessor
{
    public async Task<CreatePermissionResult> CreatePermissionAsync(CreatePermissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var permission = request.ToPermission();
        var validation = validationProvider.ValidateAndLog(permission);
        if (!validation.IsValid)
        {
            return new CreatePermissionResult(
                CreatePermissionResultCode.ValidationError,
                validation.Message,
                Guid.Empty
            );
        }

        var check = await accountRepo.EvaluateAsync(
            async (q, ct) =>
                await q.Where(a => a.Id == permission.AccountId)
                    .Select(a => new
                    {
                        Existing = a.Permissions!.Where(p =>
                                p.ResourceType == permission.ResourceType
                                && p.ResourceId == permission.ResourceId
                                && p.Create == permission.Create
                                && p.Read == permission.Read
                                && p.Update == permission.Update
                                && p.Delete == permission.Delete
                                && p.Execute == permission.Execute
                            )
                            .Select(p => new { p.Id, p.Description })
                            .FirstOrDefault(),
                    })
                    .FirstOrDefaultAsync(ct)
        );
        if (check == null)
        {
            logger.LogWarning("Account with Id {AccountId} not found", permission.AccountId);
            return new CreatePermissionResult(
                CreatePermissionResultCode.AccountNotFoundError,
                $"Account with Id {permission.AccountId} not found",
                Guid.Empty
            );
        }

        if (check.Existing != null)
        {
            logger.LogWarning(
                "Permission {PermissionId} already grants {ResourceType} - {ResourceId}",
                check.Existing.Id,
                permission.ResourceType,
                permission.ResourceId
            );
            return new CreatePermissionResult(
                CreatePermissionResultCode.PermissionExistsError,
                $"You already have this permission: \"{check.Existing.Description ?? permission.DisplayName}\" ({check.Existing.Id})",
                Guid.Empty
            );
        }

        var permissionEntity = permission.ToEntity();
        permissionEntity.Id = Guid.CreateVersion7();
        var created = await permissionRepo.CreateAsync(permissionEntity);

        return new CreatePermissionResult(
            CreatePermissionResultCode.Success,
            "Permission created successfully",
            created.Id
        );
    }

    public async Task CreateDefaultSystemPermissionsAsync(Guid accountId)
    {
        var ownerRole = await roleRepo.GetAsync(r =>
            r.AccountId == accountId && r.Name == Role.OWNER_ROLE_NAME
        );

        PermissionEntity[] permissionEntities =
        [
            .. resourceTypeRegistry
                .GetAll()
                .Where(t => t.OwnerActions.Count > 0)
                .Select(t =>
                {
                    var permission = t.ToOwnerDefaultEntity(accountId);
                    permission.Roles = ownerRole != null ? [ownerRole] : [];
                    return permission;
                }),
        ];

        await permissionRepo.CreateAsync(permissionEntities);
    }

    public async Task<int> CreateMissingOwnerDefaultsAsync()
    {
        var types = resourceTypeRegistry.GetAll().Where(t => t.OwnerActions.Count > 0).ToList();
        if (types.Count == 0)
            return 0;

        var platformAccountId = (await accountRepo.GetAsync(a => a.IsPlatformAccount))?.Id;
        var ownerRoles = await roleRepo.ListAsync(r =>
            r.IsSystemDefined && r.Name == Role.OWNER_ROLE_NAME && r.AccountId != platformAccountId
        );
        var present = (
            await permissionRepo.QueryAsync(q =>
                q.Where(p => p.IsSystemDefined && p.ResourceId == Guid.Empty)
                    .Select(p => new { p.AccountId, p.ResourceType })
            )
        )
            .Select(p => (p.AccountId, ResourceType: p.ResourceType.ToLowerInvariant()))
            .ToHashSet();

        var created = new List<PermissionEntity>();
        var promoted = 0;
        foreach (var ownerRole in ownerRoles)
        {
            foreach (
                var type in types.Where(t =>
                    !present.Contains((ownerRole.AccountId, t.Name.ToLowerInvariant()))
                )
            )
            {
                var owner = type.ToOwnerDefaultEntity(ownerRole.AccountId);
                var existing = await permissionRepo.GetAsync(
                    p =>
                        p.AccountId == owner.AccountId
                        && p.ResourceType == owner.ResourceType
                        && p.ResourceId == Guid.Empty
                        && p.Create == owner.Create
                        && p.Read == owner.Read
                        && p.Update == owner.Update
                        && p.Delete == owner.Delete
                        && p.Execute == owner.Execute,
                    include: q => q.Include(p => p.Roles)
                );
                if (existing is null)
                {
                    owner.Roles = [ownerRole];
                    created.Add(owner);
                    continue;
                }

                existing.IsSystemDefined = true;
                if (!existing.Roles!.Any(r => r.Id == ownerRole.Id))
                    existing.Roles!.Add(ownerRole);
                await permissionRepo.UpdateAsync(existing);
                promoted++;
            }
        }

        if (created.Count > 0)
            await permissionRepo.CreateAsync([.. created]);

        var added = created.Count + promoted;
        if (added > 0)
        {
            logger.LogInformation(
                "Gave existing Owner roles {Count} missing owner default permissions",
                added
            );
        }
        return added;
    }

    public async Task<ListResult<Permission>> ListPermissionsAsync(
        ListPermissionsRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    )
    {
        return await ListQueryHelper.ExecuteListAsync(
            permissionRepo,
            p => p.AccountId == request.AccountId,
            request.Filter,
            request.Order,
            request.Skip,
            request.Take,
            e => e.ToModel(),
            authorizedResourceIds
        );
    }

    public async Task<GetResult<Permission>> GetPermissionByIdAsync(
        Guid permissionId,
        bool hydrate,
        AccountScope accountId
    )
    {
        var permissionEntity = hydrate
            ? await permissionRepo.GetAsync(
                accountId.ByIdPredicate<PermissionEntity>(permissionId),
                include: q => q.Include(p => p.Roles)
            )
            : await permissionRepo.GetAsync(
                accountId.ByIdPredicate<PermissionEntity>(permissionId)
            );

        if (permissionEntity == null)
        {
            logger.LogInformation(
                "Permission with Id {PermissionId} not found for account {AccountId}",
                permissionId,
                accountId
            );
            return new GetResult<Permission>(
                RetrieveResultCode.NotFoundError,
                accountId == default
                    ? $"Permission with Id {permissionId} not found"
                    : $"Permission with Id {permissionId} not found for account {accountId}",
                null
            );
        }

        var permission = permissionEntity.ToModel();

        if (hydrate && permissionEntity.Roles != null)
        {
            permission.Roles = permissionEntity.Roles.Select(r => r.ToChildRef()).ToList();
        }

        return new GetResult<Permission>(RetrieveResultCode.Success, string.Empty, permission);
    }

    public async Task<List<EffectivePermission>> GetEffectivePermissionsForUserAsync(
        string resourceType,
        Guid resourceId,
        Guid userId,
        Guid accountId
    )
    {
        var effectivePermissions = await permissionRepo.QueryAsync(q =>
            q.Where(p =>
                    (p.AccountId == accountId || (p.Account != null && p.Account.IsPlatformAccount))
                    && p.ResourceType == resourceType
                    && (p.ResourceId == resourceId || p.ResourceId == Guid.Empty)
                    && p.Roles!.Any(r =>
                        r.Users!.Any(u => u.Id == userId)
                        || r.Groups!.Any(g => g.Users!.Any(u => u.Id == userId))
                    )
                )
                .Select(p => new EffectivePermission
                {
                    PermissionId = p.Id,
                    Create = p.Create,
                    Read = p.Read,
                    Update = p.Update,
                    Delete = p.Delete,
                    Execute = p.Execute,
                    Description = p.Description,
                    ResourceType = p.ResourceType,
                    ResourceId = p.ResourceId,
                    Roles = p.Roles!.Where(r =>
                            r.Users!.Any(u => u.Id == userId)
                            || r.Groups!.Any(g => g.Users!.Any(u => u.Id == userId))
                        )
                        .Select(r => new EffectiveRole
                        {
                            RoleId = r.Id,
                            RoleName = r.Name,
                            IsDirect = r.Users!.Any(u => u.Id == userId),
                            ViaPlatformAccount = r.AccountId != accountId,
                            Groups = r.Groups!.Where(g => g.Users!.Any(u => u.Id == userId))
                                .Select(g => new EffectiveGroup
                                {
                                    GroupId = g.Id,
                                    GroupName = g.Name,
                                })
                                .ToList(),
                        })
                        .ToList(),
                })
        );

        return effectivePermissions.ToList();
    }

    public async Task<ModifyResult> UpdatePermissionAsync(UpdatePermissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var entity = await permissionRepo.GetAsync(
            AccountScope.Of(request.AccountId).ByIdPredicate<PermissionEntity>(request.PermissionId)
        );
        if (entity == null)
        {
            logger.LogWarning("Permission with Id {PermissionId} not found", request.PermissionId);
            return new ModifyResult(
                ModifyResultCode.NotFoundError,
                $"Permission with Id {request.PermissionId} not found"
            );
        }

        entity.Description = string.IsNullOrWhiteSpace(request.Description)
            ? null
            : request.Description.Trim();
        await permissionRepo.UpdateAsync(entity);
        return new ModifyResult(ModifyResultCode.Success, string.Empty);
    }

    public async Task<DeletePermissionResult> DeletePermissionAsync(
        Guid permissionId,
        AccountScope accountId
    )
    {
        var permissionEntity = await permissionRepo.GetAsync(
            accountId.ByIdPredicate<PermissionEntity>(permissionId),
            include: q => q.Include(p => p.Roles)
        );
        if (permissionEntity == null)
        {
            logger.LogWarning("Permission with Id {PermissionId} not found", permissionId);
            return new DeletePermissionResult(
                DeletePermissionResultCode.PermissionNotFoundError,
                $"Permission with Id {permissionId} not found"
            );
        }

        if (permissionEntity.IsSystemDefined)
        {
            logger.LogWarning(
                "Cannot delete system-defined permission with Id {PermissionId}",
                permissionId
            );
            return new DeletePermissionResult(
                DeletePermissionResultCode.SystemDefinedPermissionError,
                $"Cannot delete system-defined permission. System-defined permissions are required for account ownership and access control."
            );
        }

        permissionEntity.Roles?.Clear();

        await permissionRepo.DeleteAsync(permissionEntity);

        logger.LogInformation("Permission with Id {PermissionId} deleted", permissionId);
        return new DeletePermissionResult(DeletePermissionResultCode.Success, string.Empty);
    }
}
