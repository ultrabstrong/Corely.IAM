using Corely.IAM.Audits.Enums;
using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.Services;

internal class AuditServiceAuthorizationDecorator(
    IAuditService inner,
    IAuthorizationProvider authorizationProvider,
    IAuditAccessProvider auditAccessProvider
) : IAuditService
{
    private const string UNAUTHORIZED = "Unauthorized";

    public Task<RetrieveListResult<AuditEntry>> ListEntriesAsync(ListAuditEntriesRequest request) =>
        authorizationProvider.HasUserContext()
            ? inner.ListEntriesAsync(request)
            : Task.FromResult(
                new RetrieveListResult<AuditEntry>(
                    RetrieveResultCode.UnauthorizedError,
                    UNAUTHORIZED,
                    null
                )
            );

    public Task<RetrieveSingleResult<AuditEntry>> GetEntryAsync(Guid entryId) =>
        authorizationProvider.HasUserContext()
            ? inner.GetEntryAsync(entryId)
            : Task.FromResult(
                new RetrieveSingleResult<AuditEntry>(
                    RetrieveResultCode.UnauthorizedError,
                    UNAUTHORIZED,
                    null,
                    null
                )
            );

    public Task<ExportAuditEntriesResult> ExportEntriesAsync(AuditEntryFilter filter) =>
        authorizationProvider.HasUserContext()
            ? inner.ExportEntriesAsync(filter)
            : Task.FromResult(
                new ExportAuditEntriesResult(
                    RetrieveResultCode.UnauthorizedError,
                    UNAUTHORIZED,
                    null,
                    0,
                    false
                )
            );

    public Task<ListAuditAccountsResult> ListAuditAccountsAsync(AuthAction action) =>
        authorizationProvider.HasUserContext()
            ? inner.ListAuditAccountsAsync(action)
            : Task.FromResult(
                new ListAuditAccountsResult(
                    RetrieveResultCode.UnauthorizedError,
                    UNAUTHORIZED,
                    [],
                    false,
                    []
                )
            );

    public async Task<PurgeAuditEntriesResult> CountPurgeableEntriesAsync(
        PurgeAuditEntriesRequest request
    ) =>
        await CanPurgeAsync(request)
            ? await inner.CountPurgeableEntriesAsync(request)
            : new PurgeAuditEntriesResult(
                PurgeAuditEntriesResultCode.UnauthorizedError,
                UNAUTHORIZED,
                0
            );

    public async Task<PurgeAuditEntriesResult> PurgeEntriesAsync(
        PurgeAuditEntriesRequest request
    ) =>
        await CanPurgeAsync(request)
            ? await inner.PurgeEntriesAsync(request)
            : new PurgeAuditEntriesResult(
                PurgeAuditEntriesResultCode.UnauthorizedError,
                UNAUTHORIZED,
                0
            );

    public async Task<GetAccountAuditSettingsResult> GetAccountSettingsAsync(Guid accountId) =>
        await IsAuthorizedForAccountSettingsAsync(AuthAction.Read, accountId)
            ? await inner.GetAccountSettingsAsync(accountId)
            : new GetAccountAuditSettingsResult(
                RetrieveResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null,
                AuditActions.None,
                0
            );

    public async Task<ModifyResult> UpdateAccountSettingsAsync(
        UpdateAccountAuditSettingsRequest request
    ) =>
        await IsAuthorizedForAccountSettingsAsync(AuthAction.Update, request.AccountId)
            ? await inner.UpdateAccountSettingsAsync(request)
            : new ModifyResult(ModifyResultCode.UnauthorizedError, UNAUTHORIZED);

    public async Task<GetPlatformSettingsResult> GetPlatformSettingsAsync() =>
        await auditAccessProvider.HoldsInPlatformAccountAsync(
            AuthAction.Read,
            PlatformSettings.RESOURCE_TYPE
        )
            ? await inner.GetPlatformSettingsAsync()
            : new GetPlatformSettingsResult(
                RetrieveResultCode.UnauthorizedError,
                UNAUTHORIZED,
                null
            );

    public async Task<ModifyResult> UpdatePlatformSettingsAsync(PlatformSettings settings) =>
        await auditAccessProvider.HoldsInPlatformAccountAsync(
            AuthAction.Update,
            PlatformSettings.RESOURCE_TYPE
        )
            ? await inner.UpdatePlatformSettingsAsync(settings)
            : new ModifyResult(ModifyResultCode.UnauthorizedError, UNAUTHORIZED);

    public Task<DeleteExpiredAuditEntriesResult> DeleteExpiredEntriesAsync() =>
        authorizationProvider.HasUserContext() && !authorizationProvider.IsNonSystemUserContext()
            ? inner.DeleteExpiredEntriesAsync()
            : Task.FromResult(
                new DeleteExpiredAuditEntriesResult(
                    DeleteExpiredAuditEntriesResultCode.UnauthorizedError,
                    "Deleting expired audit entries requires system context",
                    0
                )
            );

    private async Task<bool> CanPurgeAsync(PurgeAuditEntriesRequest request) =>
        (await auditAccessProvider.GetAccessAsync(AuthAction.Delete)).CanReach(request.AccountId);

    private async Task<bool> IsAuthorizedForAccountSettingsAsync(
        AuthAction action,
        Guid accountId
    ) =>
        authorizationProvider.HasAccountContext(accountId)
        && await authorizationProvider.IsAuthorizedAsync(
            action,
            AccountAuditSettings.RESOURCE_TYPE
        );
}
