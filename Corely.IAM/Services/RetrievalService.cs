using Corely.Common.Extensions;
using Corely.IAM.Accounts.Models;
using Corely.IAM.Accounts.Processors;
using Corely.IAM.ApiKeys.Models;
using Corely.IAM.ApiKeys.Processors;
using Corely.IAM.Groups.Models;
using Corely.IAM.Groups.Processors;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Processors;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Permissions.Processors;
using Corely.IAM.Roles.Models;
using Corely.IAM.Roles.Processors;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Mappers;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Processors;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Processors;
using Corely.IAM.Users.Providers;
using Corely.Security.Encryption.Factories;

namespace Corely.IAM.Services;

internal class RetrievalService(
    IPermissionProcessor permissionProcessor,
    IGroupProcessor groupProcessor,
    IRoleProcessor roleProcessor,
    IUserProcessor userProcessor,
    IAccountProcessor accountProcessor,
    IApiKeyProcessor apiKeyProcessor,
    ISecurityProvider securityProvider,
    ISymmetricEncryptionProviderFactory symmetricEncryptionProviderFactory,
    IUserContextProvider userContextProvider,
    IAccountKeyProcessor accountKeyProcessor,
    IPasskeyProcessor passkeyProcessor
) : IRetrievalService
{
    private readonly IPasskeyProcessor _passkeyProcessor = passkeyProcessor.ThrowIfNull(
        nameof(passkeyProcessor)
    );
    private readonly IPermissionProcessor _permissionProcessor = permissionProcessor.ThrowIfNull(
        nameof(permissionProcessor)
    );
    private readonly IGroupProcessor _groupProcessor = groupProcessor.ThrowIfNull(
        nameof(groupProcessor)
    );
    private readonly IRoleProcessor _roleProcessor = roleProcessor.ThrowIfNull(
        nameof(roleProcessor)
    );
    private readonly IUserProcessor _userProcessor = userProcessor.ThrowIfNull(
        nameof(userProcessor)
    );
    private readonly IAccountProcessor _accountProcessor = accountProcessor.ThrowIfNull(
        nameof(accountProcessor)
    );
    private readonly IApiKeyProcessor _apiKeyProcessor = apiKeyProcessor.ThrowIfNull(
        nameof(apiKeyProcessor)
    );
    private readonly ISecurityProvider _securityProvider = securityProvider.ThrowIfNull(
        nameof(securityProvider)
    );
    private readonly ISymmetricEncryptionProviderFactory _symmetricEncryptionProviderFactory =
        symmetricEncryptionProviderFactory.ThrowIfNull(nameof(symmetricEncryptionProviderFactory));
    private readonly IUserContextProvider _userContextProvider = userContextProvider.ThrowIfNull(
        nameof(userContextProvider)
    );
    private readonly IAccountKeyProcessor _accountKeyProcessor = accountKeyProcessor.ThrowIfNull(
        nameof(accountKeyProcessor)
    );

    public async Task<RetrieveListResult<Permission>> ListPermissionsAsync(
        ListPermissionsRequest request
    ) => (await _permissionProcessor.ListPermissionsAsync(request)).ToRetrieveListResult();

    public async Task<RetrieveSingleResult<Permission>> GetPermissionAsync(
        Guid permissionId,
        bool hydrate = false
    )
    {
        var result = await _permissionProcessor.GetPermissionByIdAsync(
            permissionId,
            hydrate,
            GetCurrentAccountScope()
        );
        var effectivePermissions = await GetEffectivePermissionsAsync(
            Permission.RESOURCE_TYPE,
            permissionId
        );
        return new RetrieveSingleResult<Permission>(
            result.ResultCode,
            result.Message,
            result.Data,
            effectivePermissions
        );
    }

    public async Task<RetrieveListResult<Group>> ListGroupsAsync(ListGroupsRequest request) =>
        (await _groupProcessor.ListGroupsAsync(request)).ToRetrieveListResult();

    public async Task<RetrieveSingleResult<Group>> GetGroupAsync(Guid groupId, bool hydrate = false)
    {
        var result = await _groupProcessor.GetGroupByIdAsync(
            groupId,
            hydrate,
            GetCurrentAccountScope()
        );
        var effectivePermissions = await GetEffectivePermissionsAsync(Group.RESOURCE_TYPE, groupId);
        return new RetrieveSingleResult<Group>(
            result.ResultCode,
            result.Message,
            result.Data,
            effectivePermissions
        );
    }

    public async Task<RetrieveListResult<Role>> ListRolesAsync(ListRolesRequest request) =>
        (await _roleProcessor.ListRolesAsync(request)).ToRetrieveListResult();

    public async Task<RetrieveSingleResult<Role>> GetRoleAsync(Guid roleId, bool hydrate = false)
    {
        var result = await _roleProcessor.GetRoleByIdAsync(
            roleId,
            hydrate,
            GetCurrentAccountScope()
        );
        var effectivePermissions = await GetEffectivePermissionsAsync(Role.RESOURCE_TYPE, roleId);
        return new RetrieveSingleResult<Role>(
            result.ResultCode,
            result.Message,
            result.Data,
            effectivePermissions
        );
    }

    public async Task<RetrieveListResult<ApiKey>> ListApiKeysAsync(ListApiKeysRequest request) =>
        (await _apiKeyProcessor.ListApiKeysAsync(request)).ToRetrieveListResult();

    public async Task<RetrieveSingleResult<ApiKey>> GetApiKeyAsync(
        Guid apiKeyId,
        bool hydrate = false
    )
    {
        var result = await _apiKeyProcessor.GetApiKeyByIdAsync(
            apiKeyId,
            hydrate,
            GetCurrentAccountScope()
        );
        var effectivePermissions = await GetEffectivePermissionsAsync(
            ApiKey.RESOURCE_TYPE,
            apiKeyId
        );
        return new RetrieveSingleResult<ApiKey>(
            result.ResultCode,
            result.Message,
            result.Data,
            effectivePermissions
        );
    }

    public async Task<RetrieveListResult<User>> ListUsersAsync(ListUsersRequest request) =>
        (await _userProcessor.ListUsersAsync(request)).ToRetrieveListResult();

    public async Task<RetrieveSingleResult<User>> GetUserAsync(Guid userId, bool hydrate = false)
    {
        var result = await _userProcessor.GetUserByIdAsync(
            userId,
            hydrate,
            GetCurrentAccountScope()
        );
        var effectivePermissions = await GetEffectivePermissionsAsync(User.RESOURCE_TYPE, userId);
        return new RetrieveSingleResult<User>(
            result.ResultCode,
            result.Message,
            result.Data,
            effectivePermissions
        );
    }

    public async Task<RetrieveListResult<Account>> ListAccountsAsync(ListAccountsRequest request) =>
        (await _accountProcessor.ListAccountsAsync(request)).ToRetrieveListResult();

    public async Task<RetrieveSingleResult<Account>> GetAccountAsync(
        Guid accountId,
        bool hydrate = false
    )
    {
        var result = await _accountProcessor.GetAccountByIdAsync(accountId, hydrate);
        var effectivePermissions = await GetEffectivePermissionsAsync(
            Account.RESOURCE_TYPE,
            accountId
        );
        return new RetrieveSingleResult<Account>(
            result.ResultCode,
            result.Message,
            result.Data,
            effectivePermissions
        );
    }

    public async Task<
        RetrieveSingleResult<List<EffectivePermission>>
    > GetCurrentUserEffectivePermissionsAsync(string resourceType, Guid? resourceId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);

        if (!HasUserInAnAccount(_userContextProvider.GetUserContext()))
        {
            return new RetrieveSingleResult<List<EffectivePermission>>(
                RetrieveResultCode.UnauthorizedError,
                "Only a signed in user in an account has effective permissions",
                null,
                null
            );
        }

        return new RetrieveSingleResult<List<EffectivePermission>>(
            RetrieveResultCode.Success,
            string.Empty,
            await GetEffectivePermissionsAsync(resourceType, resourceId ?? Guid.Empty),
            null
        );
    }

    private async Task<List<EffectivePermission>> GetEffectivePermissionsAsync(
        string resourceType,
        Guid resourceId
    )
    {
        var userContext = _userContextProvider.GetUserContext();
        if (!HasUserInAnAccount(userContext))
            return [];

        return await _permissionProcessor.GetEffectivePermissionsForUserAsync(
            resourceType,
            resourceId,
            userContext!.User!.Id,
            userContext.CurrentAccount!.Id
        );
    }

    private static bool HasUserInAnAccount(UserContext? userContext) =>
        userContext is { User: not null, IsSystemContext: false, CurrentAccount: not null };

    private AccountScope GetCurrentAccountScope() =>
        _userContextProvider.GetUserContext()?.CurrentAccountScope ?? default;

    public async Task<
        RetrieveSingleResult<IIamSymmetricEncryptionProvider>
    > GetAccountSymmetricEncryptionProviderAsync(Guid accountId)
    {
        var keysResult = await _accountProcessor.GetAccountKeysAsync(accountId);
        if (keysResult.ResultCode != RetrieveResultCode.Success || keysResult.Data == null)
        {
            return new RetrieveSingleResult<IIamSymmetricEncryptionProvider>(
                keysResult.ResultCode,
                keysResult.Message,
                null,
                null
            );
        }

        var symmetricKeyEntities = keysResult.Data.SymmetricKeys.Versions(KeyUsedFor.Encryption);
        if (symmetricKeyEntities.Count == 0)
        {
            return new RetrieveSingleResult<IIamSymmetricEncryptionProvider>(
                RetrieveResultCode.NotFoundError,
                "Symmetric encryption key not found for account",
                null,
                null
            );
        }

        var provider = _securityProvider.BuildSymmetricEncryptionProvider([
            .. symmetricKeyEntities.Select(k => k.ToModel(_symmetricEncryptionProviderFactory)),
        ]);
        return new RetrieveSingleResult<IIamSymmetricEncryptionProvider>(
            RetrieveResultCode.Success,
            string.Empty,
            provider,
            null
        );
    }

    public async Task<
        RetrieveSingleResult<IIamAsymmetricEncryptionProvider>
    > GetAccountAsymmetricEncryptionProviderAsync(Guid accountId)
    {
        var keysResult = await _accountProcessor.GetAccountKeysAsync(accountId);
        if (keysResult.ResultCode != RetrieveResultCode.Success || keysResult.Data == null)
        {
            return new RetrieveSingleResult<IIamAsymmetricEncryptionProvider>(
                keysResult.ResultCode,
                keysResult.Message,
                null,
                null
            );
        }

        var asymmetricKeyEntities = keysResult.Data.AsymmetricKeys.Versions(KeyUsedFor.Encryption);
        if (asymmetricKeyEntities.Count == 0)
        {
            return new RetrieveSingleResult<IIamAsymmetricEncryptionProvider>(
                RetrieveResultCode.NotFoundError,
                "Asymmetric encryption key not found for account",
                null,
                null
            );
        }

        var provider = _securityProvider.BuildAsymmetricEncryptionProvider([
            .. asymmetricKeyEntities.Select(k => k.ToModel(_symmetricEncryptionProviderFactory)),
        ]);
        return new RetrieveSingleResult<IIamAsymmetricEncryptionProvider>(
            RetrieveResultCode.Success,
            string.Empty,
            provider,
            null
        );
    }

    public async Task<
        RetrieveSingleResult<IIamAsymmetricSignatureProvider>
    > GetAccountAsymmetricSignatureProviderAsync(Guid accountId)
    {
        var keysResult = await _accountProcessor.GetAccountKeysAsync(accountId);
        if (keysResult.ResultCode != RetrieveResultCode.Success || keysResult.Data == null)
        {
            return new RetrieveSingleResult<IIamAsymmetricSignatureProvider>(
                keysResult.ResultCode,
                keysResult.Message,
                null,
                null
            );
        }

        var asymmetricKeyEntities = keysResult.Data.AsymmetricKeys.Versions(KeyUsedFor.Signature);
        if (asymmetricKeyEntities.Count == 0)
        {
            return new RetrieveSingleResult<IIamAsymmetricSignatureProvider>(
                RetrieveResultCode.NotFoundError,
                "Asymmetric signature key not found for account",
                null,
                null
            );
        }

        var provider = _securityProvider.BuildAsymmetricSignatureProvider([
            .. asymmetricKeyEntities.Select(k => k.ToModel(_symmetricEncryptionProviderFactory)),
        ]);
        return new RetrieveSingleResult<IIamAsymmetricSignatureProvider>(
            RetrieveResultCode.Success,
            string.Empty,
            provider,
            null
        );
    }

    public async Task<RetrieveSingleResult<AccountJsonWebKeySet>> GetAccountJsonWebKeySetAsync(
        Guid accountId
    )
    {
        var result = await _accountKeyProcessor.GetJsonWebKeySetAsync(accountId);
        return new RetrieveSingleResult<AccountJsonWebKeySet>(
            result.ResultCode,
            result.Message,
            result.Data,
            null
        );
    }

    public Task<RevealAccountKeyResult> RevealAccountKeyAsync(RevealAccountKeyRequest request) =>
        _accountKeyProcessor.RevealKeyAsync(request);

    public async Task<
        RetrieveSingleResult<IIamSymmetricEncryptionProvider>
    > GetUserSymmetricEncryptionProviderAsync()
    {
        var keysResult = await _userProcessor.GetCurrentUserKeysAsync();
        if (keysResult.ResultCode != RetrieveResultCode.Success || keysResult.Data == null)
        {
            return new RetrieveSingleResult<IIamSymmetricEncryptionProvider>(
                keysResult.ResultCode,
                keysResult.Message,
                null,
                null
            );
        }

        var symmetricKeyEntities = keysResult.Data.SymmetricKeys.Versions(KeyUsedFor.Encryption);
        if (symmetricKeyEntities.Count == 0)
        {
            return new RetrieveSingleResult<IIamSymmetricEncryptionProvider>(
                RetrieveResultCode.NotFoundError,
                "Symmetric encryption key not found for user",
                null,
                null
            );
        }

        var provider = _securityProvider.BuildSymmetricEncryptionProvider([
            .. symmetricKeyEntities.Select(k => k.ToModel(_symmetricEncryptionProviderFactory)),
        ]);
        return new RetrieveSingleResult<IIamSymmetricEncryptionProvider>(
            RetrieveResultCode.Success,
            string.Empty,
            provider,
            null
        );
    }

    public async Task<
        RetrieveSingleResult<IIamAsymmetricEncryptionProvider>
    > GetUserAsymmetricEncryptionProviderAsync()
    {
        var keysResult = await _userProcessor.GetCurrentUserKeysAsync();
        if (keysResult.ResultCode != RetrieveResultCode.Success || keysResult.Data == null)
        {
            return new RetrieveSingleResult<IIamAsymmetricEncryptionProvider>(
                keysResult.ResultCode,
                keysResult.Message,
                null,
                null
            );
        }

        var asymmetricKeyEntities = keysResult.Data.AsymmetricKeys.Versions(KeyUsedFor.Encryption);
        if (asymmetricKeyEntities.Count == 0)
        {
            return new RetrieveSingleResult<IIamAsymmetricEncryptionProvider>(
                RetrieveResultCode.NotFoundError,
                "Asymmetric encryption key not found for user",
                null,
                null
            );
        }

        var provider = _securityProvider.BuildAsymmetricEncryptionProvider([
            .. asymmetricKeyEntities.Select(k => k.ToModel(_symmetricEncryptionProviderFactory)),
        ]);
        return new RetrieveSingleResult<IIamAsymmetricEncryptionProvider>(
            RetrieveResultCode.Success,
            string.Empty,
            provider,
            null
        );
    }

    public async Task<
        RetrieveSingleResult<IIamAsymmetricSignatureProvider>
    > GetUserAsymmetricSignatureProviderAsync()
    {
        var keysResult = await _userProcessor.GetCurrentUserKeysAsync();
        if (keysResult.ResultCode != RetrieveResultCode.Success || keysResult.Data == null)
        {
            return new RetrieveSingleResult<IIamAsymmetricSignatureProvider>(
                keysResult.ResultCode,
                keysResult.Message,
                null,
                null
            );
        }

        var asymmetricKeyEntities = keysResult.Data.AsymmetricKeys.Versions(KeyUsedFor.Signature);
        if (asymmetricKeyEntities.Count == 0)
        {
            return new RetrieveSingleResult<IIamAsymmetricSignatureProvider>(
                RetrieveResultCode.NotFoundError,
                "Asymmetric signature key not found for user",
                null,
                null
            );
        }

        var provider = _securityProvider.BuildAsymmetricSignatureProvider([
            .. asymmetricKeyEntities.Select(k => k.ToModel(_symmetricEncryptionProviderFactory)),
        ]);
        return new RetrieveSingleResult<IIamAsymmetricSignatureProvider>(
            RetrieveResultCode.Success,
            string.Empty,
            provider,
            null
        );
    }

    public async Task<RetrieveSingleResult<List<Passkey>>> ListPasskeysAsync() =>
        await _passkeyProcessor.ListPasskeysAsync(
            _userContextProvider.GetUserContext()?.User?.Id ?? Guid.Empty
        );
}
