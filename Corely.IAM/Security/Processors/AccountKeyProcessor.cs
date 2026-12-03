using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Accounts.Entities;
using Corely.IAM.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Mappers;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Models.Extensions;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Providers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Security.Processors;

internal class AccountKeyProcessor(
    IReadonlyRepo<AccountEntity> accountRepo,
    ISecurityProvider securityProvider,
    IReauthenticationProvider reauthenticationProvider,
    IUserContextProvider userContextProvider,
    ILogger<AccountKeyProcessor> logger
) : IAccountKeyProcessor
{
    public async Task<GetResult<AccountJsonWebKeySet>> GetJsonWebKeySetAsync(Guid accountId)
    {
        var account = await accountRepo.GetAsync(
            a => a.Id == accountId,
            include: q => q.Include(a => a.AsymmetricKeys)
        );
        if (account == null)
        {
            return new GetResult<AccountJsonWebKeySet>(
                RetrieveResultCode.NotFoundError,
                $"Account with Id {accountId} not found",
                null
            );
        }

        var signingKeys = account
            .AsymmetricKeys.TrustedVersions(KeyUsedFor.Signature)
            .OrderByDescending(k => k.Version);
        var encryptionKey = account.AsymmetricKeys.CurrentVersion(KeyUsedFor.Encryption);

        List<AccountJsonWebKey> keys = [];
        foreach (
            var key in encryptionKey is null ? signingKeys : signingKeys.Prepend(encryptionKey)
        )
        {
            if (key.ToAccountJsonWebKey(accountId) is { } jsonWebKey)
            {
                keys.Add(jsonWebKey);
                continue;
            }

            logger.LogWarning(
                "Version {Version} of account {AccountId}'s {KeyUsedFor} key uses {ProviderName}, which has no standard JSON Web Key form; it is left out of the key set",
                key.Version,
                accountId,
                key.KeyUsedFor,
                key.ProviderName
            );
        }

        return new GetResult<AccountJsonWebKeySet>(
            RetrieveResultCode.Success,
            string.Empty,
            new AccountJsonWebKeySet(keys)
        );
    }

    public async Task<RevealAccountKeyResult> RevealKeyAsync(RevealAccountKeyRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var userId =
            userContextProvider.GetUserContext()?.User?.Id
            ?? throw new InvalidOperationException(
                "A non-system user context is required to reveal an account key."
            );

        var proof = await reauthenticationProvider.VerifyAccountKeyProofAsync(
            userId,
            request.Proof
        );
        if (proof.ResultCode != ReauthenticationResultCode.Success)
        {
            return new RevealAccountKeyResult(
                proof.ResultCode.ToRevealAccountKeyResultCode(),
                proof.Message
            );
        }

        var account = await accountRepo.GetAsync(
            a => a.Id == request.AccountId,
            include: q => q.Include(a => a.SymmetricKeys).Include(a => a.AsymmetricKeys)
        );

        var result = request.KeyType switch
        {
            KeyType.SymmetricEncryption
                when account?.SymmetricKeys.CurrentVersion(KeyUsedFor.Encryption) is { } key =>
                Revealed(key.EncryptedKey, key.ProviderName, key.Version),
            KeyType.AsymmetricEncryption
                when account?.AsymmetricKeys.CurrentVersion(KeyUsedFor.Encryption) is { } key =>
                Revealed(key.EncryptedPrivateKey, key.ProviderName, key.Version),
            KeyType.AsymmetricSignature
                when account?.AsymmetricKeys.CurrentVersion(KeyUsedFor.Signature) is { } key =>
                Revealed(key.EncryptedPrivateKey, key.ProviderName, key.Version),
            _ => new RevealAccountKeyResult(
                RevealAccountKeyResultCode.NotFoundError,
                $"No {request.KeyType} key found for account {request.AccountId}"
            ),
        };

        logger.LogInformation(
            "User {UserId} requested the {KeyType} key of account {AccountId}: {ResultCode}",
            userId,
            request.KeyType,
            request.AccountId,
            result.ResultCode
        );
        return result;
    }

    private RevealAccountKeyResult Revealed(
        string encryptedKey,
        string providerName,
        int version
    ) =>
        new(
            RevealAccountKeyResultCode.Success,
            string.Empty,
            securityProvider.DecryptWithSystemKey(encryptedKey),
            providerName,
            version
        );
}
