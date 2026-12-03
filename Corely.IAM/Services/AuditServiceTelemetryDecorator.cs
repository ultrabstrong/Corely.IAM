using Corely.IAM.Audits.Models;
using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Enums;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class AuditServiceTelemetryDecorator(
    IAuditService inner,
    ILogger<AuditServiceTelemetryDecorator> logger
) : IAuditService
{
    public async Task<RetrieveListResult<AuditEntry>> ListEntriesAsync(
        ListAuditEntriesRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuditService),
            request,
            () => inner.ListEntriesAsync(request)
        );

    public async Task<RetrieveSingleResult<AuditEntry>> GetEntryAsync(Guid entryId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuditService),
            entryId,
            () => inner.GetEntryAsync(entryId)
        );

    public async Task<ExportAuditEntriesResult> ExportEntriesAsync(AuditEntryFilter filter) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuditService),
            filter,
            () => inner.ExportEntriesAsync(filter)
        );

    public async Task<ListAuditAccountsResult> ListAuditAccountsAsync(AuthAction action) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuditService),
            action,
            () => inner.ListAuditAccountsAsync(action)
        );

    public async Task<PurgeAuditEntriesResult> CountPurgeableEntriesAsync(
        PurgeAuditEntriesRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuditService),
            request,
            () => inner.CountPurgeableEntriesAsync(request),
            logResult: true
        );

    public async Task<PurgeAuditEntriesResult> PurgeEntriesAsync(
        PurgeAuditEntriesRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuditService),
            request,
            () => inner.PurgeEntriesAsync(request),
            logResult: true
        );

    public async Task<GetAccountAuditSettingsResult> GetAccountSettingsAsync(Guid accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuditService),
            accountId,
            () => inner.GetAccountSettingsAsync(accountId),
            logResult: true
        );

    public async Task<ModifyResult> UpdateAccountSettingsAsync(
        UpdateAccountAuditSettingsRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuditService),
            request,
            () => inner.UpdateAccountSettingsAsync(request),
            logResult: true
        );

    public async Task<GetPlatformSettingsResult> GetPlatformSettingsAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuditService),
            () => inner.GetPlatformSettingsAsync(),
            logResult: true
        );

    public async Task<ModifyResult> UpdatePlatformSettingsAsync(PlatformSettings settings) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuditService),
            settings,
            () => inner.UpdatePlatformSettingsAsync(settings),
            logResult: true
        );

    public async Task<DeleteExpiredAuditEntriesResult> DeleteExpiredEntriesAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(AuditService),
            () => inner.DeleteExpiredEntriesAsync(),
            logResult: true
        );
}
