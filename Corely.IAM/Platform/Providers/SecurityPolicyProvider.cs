using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Platform.Entities;
using Corely.IAM.Platform.Mappers;
using Corely.IAM.Platform.Models;

namespace Corely.IAM.Platform.Providers;

internal class SecurityPolicyProvider(
    IReadonlyRepo<PlatformSecuritySettingsEntity> settingsRepo,
    ConfiguredSecurityPolicy configuredPolicy,
    SecurityPolicyCache cache
) : ISecurityPolicyProvider
{
    public async Task<SecurityPolicy> GetPolicyAsync()
    {
        if (cache.TryGet(out var cached))
            return cached;

        var entity = await settingsRepo.GetAsync(s =>
            s.Id == PlatformSecuritySettingsEntity.SINGLE_ROW_ID
        );
        var policy = entity?.ToModel() ?? configuredPolicy.Policy;
        cache.Set(policy);
        return policy;
    }
}
