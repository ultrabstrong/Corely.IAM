using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Enums;

namespace Corely.IAM.Services;

internal class AuditServiceAuditDecorator(IAuditService inner, IAuditProvider auditProvider)
    : IAuditService
{
    private const string SERVICE = nameof(IAuditService);

    public Task<RetrieveListResult<AuditEntry>> ListEntriesAsync(ListAuditEntriesRequest request) =>
        auditProvider.RecordAsync(
            ReadAudit(request.Filter?.AccountId),
            () => inner.ListEntriesAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<AuditEntry>> GetEntryAsync(Guid entryId) =>
        auditProvider.RecordAsync(
            ReadAudit(null) with
            {
                ResourceIds = [entryId],
            },
            () => inner.GetEntryAsync(entryId),
            r => AuditOutcome.Of(r.ResultCode) with { AccountId = r.Item?.AccountId }
        );

    public Task<ExportAuditEntriesResult> ExportEntriesAsync(AuditEntryFilter filter) =>
        auditProvider.RecordAsync(
            ReadAudit(filter.AccountId),
            () => inner.ExportEntriesAsync(filter),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ListAuditAccountsResult> ListAuditAccountsAsync(AuthAction action) =>
        auditProvider.RecordAsync(
            ReadAudit(null),
            () => inner.ListAuditAccountsAsync(action),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<PurgeAuditEntriesResult> CountPurgeableEntriesAsync(
        PurgeAuditEntriesRequest request
    ) =>
        auditProvider.RecordAsync(
            ReadAudit(request.AccountId),
            () => inner.CountPurgeableEntriesAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<PurgeAuditEntriesResult> PurgeEntriesAsync(PurgeAuditEntriesRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Delete, AuditEntry.RESOURCE_TYPE)
            {
                AccountId = request.AccountId ?? Guid.Empty,
            },
            () => inner.PurgeEntriesAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<GetAccountAuditSettingsResult> GetAccountSettingsAsync(Guid accountId) =>
        auditProvider.RecordAsync(
            AccountSettings(AuthAction.Read, accountId),
            () => inner.GetAccountSettingsAsync(accountId),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> UpdateAccountSettingsAsync(
        UpdateAccountAuditSettingsRequest request
    ) =>
        auditProvider.RecordAsync(
            AccountSettings(AuthAction.Update, request.AccountId),
            () => inner.UpdateAccountSettingsAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<GetPlatformSettingsResult> GetPlatformSettingsAsync() =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Read, PlatformSettings.RESOURCE_TYPE),
            () => inner.GetPlatformSettingsAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> UpdatePlatformSettingsAsync(PlatformSettings settings) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, PlatformSettings.RESOURCE_TYPE),
            () => inner.UpdatePlatformSettingsAsync(settings),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeleteExpiredAuditEntriesResult> DeleteExpiredEntriesAsync() =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Delete, AuditEntry.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.DeleteExpiredEntriesAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    private static AuditCall ReadAudit(Guid? accountId) =>
        new(SERVICE, AuthAction.Read, AuditEntry.RESOURCE_TYPE)
        {
            AccountId = accountId ?? Guid.Empty,
        };

    private static AuditCall AccountSettings(AuthAction action, Guid accountId) =>
        new(SERVICE, action, AccountAuditSettings.RESOURCE_TYPE)
        {
            AccountId = accountId,
            ResourceIds = [accountId],
        };
}
