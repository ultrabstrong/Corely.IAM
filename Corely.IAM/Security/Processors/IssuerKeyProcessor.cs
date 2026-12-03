using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Models;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Mappers;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.Security.Signature;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Security.Processors;

internal class IssuerKeyProcessor(
    IRepo<IssuerAsymmetricKeyEntity> issuerKeyRepo,
    ISecurityProvider securityProvider,
    IServiceScopeFactory serviceScopeFactory,
    TimeProvider timeProvider,
    ILogger<IssuerKeyProcessor> logger
) : IIssuerKeyProcessor
{
    internal const string SIGNATURE_PROVIDER = AsymmetricSignatureConstants.RSA_SHA256_CODE;

    public async Task<IssuerAsymmetricKeyEntity> GetSigningKeyAsync()
    {
        if ((await SigningKeysAsync()).CurrentVersion(KeyUsedFor.Signature) is { } current)
            return current;

        var created = await CreateFirstKeyAsync();
        return (await SigningKeysAsync()).CurrentVersion(KeyUsedFor.Signature)
            ?? created
            ?? throw new InvalidOperationException("The issuer signing key could not be created.");
    }

    public async Task<AccountJsonWebKeySet> GetJsonWebKeySetAsync()
    {
        var signingKeys = await SigningKeysAsync();
        if (signingKeys.Count == 0)
            signingKeys = [await GetSigningKeyAsync()];

        List<AccountJsonWebKey> keys = [];
        foreach (
            var key in signingKeys
                .TrustedVersions(KeyUsedFor.Signature)
                .OrderByDescending(k => k.Version)
        )
        {
            if (key.ToIssuerJsonWebKey() is { } jsonWebKey)
            {
                keys.Add(jsonWebKey);
                continue;
            }

            logger.LogWarning(
                "Version {Version} of the issuer signing key uses {ProviderName}, which has no standard JSON Web Key form; it is left out of the key set",
                key.Version,
                key.ProviderName
            );
        }

        return new AccountJsonWebKeySet(keys);
    }

    public async Task<ModifyResult> RotateAsync()
    {
        var keys = await SigningKeysAsync();
        var key = securityProvider.GetAsymmetricSignatureKeyEncryptedWithSystemKey(
            SIGNATURE_PROVIDER
        );
        key.Version = keys.NextVersion(KeyUsedFor.Signature);
        await issuerKeyRepo.CreateAsync(key.ToIssuerEntity());

        logger.LogInformation("Rotated the issuer signing key to version {Version}", key.Version);
        return new ModifyResult(ModifyResultCode.Success, string.Empty);
    }

    public async Task<CompromiseAccountKeyResult> MarkCompromisedAsync(int version)
    {
        var keys = await SigningKeysAsync();
        var current = keys.CurrentVersion(KeyUsedFor.Signature);
        var target = keys.Versions(KeyUsedFor.Signature).FirstOrDefault(k => k.Version == version);

        if (target is null)
        {
            return new CompromiseAccountKeyResult(
                CompromiseAccountKeyResultCode.NotFoundError,
                $"The issuer signing key has no version {version}"
            );
        }

        if (target.Version == current?.Version)
        {
            return new CompromiseAccountKeyResult(
                CompromiseAccountKeyResultCode.CurrentVersionError,
                $"Version {version} is the current issuer key. Rotate it first, or ID tokens could not be signed"
            );
        }

        if (target.CompromisedUtc is not null)
        {
            return new CompromiseAccountKeyResult(
                CompromiseAccountKeyResultCode.AlreadyCompromisedError,
                $"Version {version} is already marked compromised"
            );
        }

        var key = await issuerKeyRepo.GetAsync(k => k.Id == target.Id);
        key!.CompromisedUtc = timeProvider.GetUtcNow().UtcDateTime;
        await issuerKeyRepo.UpdateAsync(key);

        logger.LogWarning(
            "Marked version {Version} of the issuer signing key compromised",
            version
        );
        return new CompromiseAccountKeyResult(CompromiseAccountKeyResultCode.Success, string.Empty);
    }

    private async Task<List<IssuerAsymmetricKeyEntity>> SigningKeysAsync() =>
        await issuerKeyRepo.ListAsync(k => k.KeyUsedFor == KeyUsedFor.Signature);

    private async Task<IssuerAsymmetricKeyEntity?> CreateFirstKeyAsync()
    {
        var key = securityProvider.GetAsymmetricSignatureKeyEncryptedWithSystemKey(
            SIGNATURE_PROVIDER
        );
        key.Version = 1;

        using var scope = serviceScopeFactory.CreateScope();
        try
        {
            var created = await scope
                .ServiceProvider.GetRequiredService<IRepo<IssuerAsymmetricKeyEntity>>()
                .CreateAsync(key.ToIssuerEntity());
            logger.LogInformation("Created the issuer signing key");
            return created;
        }
        catch (DbUpdateException ex)
        {
            logger.LogInformation(
                ex,
                "Another instance created the issuer signing key first; using that one"
            );
            return null;
        }
    }
}
