using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Accounts.Entities;
using Corely.IAM.Audits.Entities;
using Corely.IAM.Audits.Enums;
using Corely.IAM.Audits.Mappers;
using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Models.Extensions;
using Corely.IAM.Platform.Entities;
using Corely.IAM.Platform.Mappers;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Services;

namespace Corely.IAM.Audits.Providers;

internal class AuditPolicy(
    IReadonlyRepo<PlatformSettingsEntity> platformSettingsRepo,
    IReadonlyRepo<AccountAuditSettingsEntity> accountSettingsRepo,
    IReadonlyRepo<AccountEntity> accountRepo,
    AuditSettingsCache cache
) : IAuditPolicy
{
    private static readonly HashSet<(string Service, string Operation)> _alwaysRecorded =
    [
        (nameof(IDeregistrationService), nameof(IDeregistrationService.DeregisterUserAsync)),
        (nameof(IDeregistrationService), nameof(IDeregistrationService.DeregisterAccountAsync)),
        (nameof(IRetrievalService), nameof(IRetrievalService.RevealAccountKeyAsync)),
        (
            nameof(IModificationService),
            nameof(IModificationService.RotateCompromisedAccountKeyAsync)
        ),
        (nameof(IModificationService), nameof(IModificationService.MarkAccountKeyCompromisedAsync)),
    ];

    public async Task<PlatformSettings> GetPlatformSettingsAsync()
    {
        if (cache.TryGetPlatform(out var cached))
            return cached;

        var entity = await platformSettingsRepo.GetAsync(p =>
            p.Id == PlatformSettingsEntity.SINGLE_ROW_ID
        );
        var settings = entity?.ToModel() ?? PlatformSettings.Default;
        cache.SetPlatform(settings);
        return settings;
    }

    public async Task<AccountAuditSettings?> GetAccountSettingsAsync(Guid accountId)
    {
        if (cache.TryGetAccount(accountId, out var cached))
            return cached;

        var entity = await accountSettingsRepo.GetAsync(s => s.AccountId == accountId);
        var settings =
            entity?.ToModel()
            ?? (
                await accountRepo.AnyAsync(a => a.Id == accountId)
                    ? AccountAuditSettings.Default(accountId)
                    : null
            );
        cache.SetAccount(accountId, settings);
        return settings;
    }

    public async Task<AuditActions> RecordedActionsAsync(AuditCohort cohort, Guid? accountId)
    {
        var platform = await GetPlatformSettingsAsync();
        var account = accountId is { } id ? await GetAccountSettingsAsync(id) : null;
        return platform.RecordedActions(cohort, account);
    }

    public async Task<bool> IsRecordedAsync(
        AuditCohort cohort,
        Guid? accountId,
        AuthAction action
    ) => (await RecordedActionsAsync(cohort, accountId)).Includes(action);

    public bool IsAlwaysRecorded(string service, string operation) =>
        _alwaysRecorded.Contains((service, operation));

    public async Task<int> RetentionDaysAsync(Guid? accountId)
    {
        var platform = await GetPlatformSettingsAsync();
        var account = accountId is { } id ? await GetAccountSettingsAsync(id) : null;
        return account?.EffectiveRetentionDays(platform)
            ?? Math.Max(platform.AuditMaxRetentionDays, 0);
    }
}
