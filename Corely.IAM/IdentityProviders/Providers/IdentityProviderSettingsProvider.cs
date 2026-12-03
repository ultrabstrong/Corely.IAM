using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.IdentityProviders.Entities;
using Corely.IAM.IdentityProviders.Enums;
using Corely.IAM.IdentityProviders.Mappers;
using Corely.IAM.IdentityProviders.Models;
using Corely.IAM.Platform.Entities;

namespace Corely.IAM.IdentityProviders.Providers;

internal class IdentityProviderSettingsProvider(
    IReadonlyRepo<IdentityProviderEntity> identityProviderRepo,
    IReadonlyRepo<PlatformSecuritySettingsEntity> securitySettingsRepo,
    ConfiguredIdentityProviders configuredProviders,
    IdentityProviderSettingsCache cache,
    IdentityProviderCredentialCipher cipher
) : IIdentityProviderSettingsProvider
{
    public async Task<IReadOnlyList<IdentityProviderSettings>> GetAllAsync() =>
        [.. (await GetStoredAsync()).Select(p => p.Settings)];

    public async Task<ResolvedIdentityProvider?> GetUsableAsync(IdentityProviderType type)
    {
        var stored = (await GetStoredAsync()).FirstOrDefault(p => p.Settings.Type == type);
        if (stored is null || !stored.Settings.IsUsable)
            return null;

        var credential =
            stored.PlainCredential
            ?? (stored.EncryptedCredential is { } encrypted ? cipher.Decrypt(encrypted) : null);
        return stored.Settings.CredentialKind == IdentityProviderCredentialKind.Certificate
            ? new ResolvedIdentityProvider(stored.Settings, null, credential)
            : new ResolvedIdentityProvider(stored.Settings, credential, null);
    }

    private async Task<IReadOnlyList<StoredIdentityProvider>> GetStoredAsync()
    {
        if (cache.TryGet(out var cached))
            return cached;

        var platformSettingsSaved = await securitySettingsRepo.AnyAsync(s =>
            s.Id == PlatformSecuritySettingsEntity.SINGLE_ROW_ID
        );
        IReadOnlyList<StoredIdentityProvider> providers = platformSettingsSaved
            ? [.. (await identityProviderRepo.ListAsync(_ => true)).Select(e => e.ToStored())]
            : configuredProviders.Providers;

        cache.Set(providers);
        return providers;
    }
}
