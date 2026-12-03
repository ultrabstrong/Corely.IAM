using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Accounts.Entities;
using Corely.IAM.Accounts.Models;
using Corely.IAM.ApiKeys.Entities;
using Corely.IAM.Audits.Entities;
using Corely.IAM.EmailVerifications.Entities;
using Corely.IAM.Invitations.Entities;
using Corely.IAM.MfaChallenges.Entities;
using Corely.IAM.Security.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Accounts.Processors;

internal class AccountClosureProcessor(
    IRepo<AccountEntity> accountRepo,
    IRepo<ApiKeyEntity> apiKeyRepo,
    IRepo<InvitationEntity> invitationRepo,
    IRepo<AuditEntryEntity> auditEntryRepo,
    IRepo<AuthTokenEntity> authTokenRepo,
    IRepo<MfaChallengeEntity> mfaChallengeRepo,
    IRepo<EmailVerificationChallengeEntity> emailVerificationChallengeRepo,
    AccountDeletionPolicy policy,
    TimeProvider timeProvider,
    ILogger<AccountClosureProcessor> logger
) : IAccountClosureProcessor
{
    public async Task<CloseAccountResult> RemoveAccountAccessAsync(Guid accountId)
    {
        var account = await accountRepo.GetAsync(
            a => a.Id == accountId,
            include: q => q.Include(a => a.Users)
        );
        if (Refusal(account, accountId) is { } refusal)
            return refusal;

        var members = account!.Users?.Count ?? 0;
        account.Users?.Clear();
        await accountRepo.UpdateAsync(account);

        var apiKeys = await apiKeyRepo.ListAsync(
            k => k.AccountId == accountId,
            include: q => q.Include(k => k.Roles).Include(k => k.Groups)
        );
        foreach (var apiKey in apiKeys)
        {
            apiKey.Roles?.Clear();
            apiKey.Groups?.Clear();
            await apiKeyRepo.UpdateAsync(apiKey);
            await apiKeyRepo.DeleteAsync(apiKey);
        }

        var pending = await invitationRepo.ListAsync(i =>
            i.AccountId == accountId && i.AcceptedByUserId == null && i.RevokedUtc == null
        );
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        foreach (var invitation in pending)
        {
            invitation.RevokedUtc = utcNow;
            await invitationRepo.UpdateAsync(invitation);
        }

        logger.LogInformation(
            "Removed access to account {AccountId}: {MemberCount} members, {ApiKeyCount} API keys and {InvitationCount} pending invitations",
            accountId,
            members,
            apiKeys.Count,
            pending.Count
        );
        return new CloseAccountResult(CloseAccountResultCode.Success, string.Empty);
    }

    public async Task<CloseAccountResult> PurgeAccountDataAsync(Guid accountId)
    {
        var account = await accountRepo.GetAsync(a => a.Id == accountId);
        if (Refusal(account, accountId) is { } refusal)
            return refusal;

        if (!policy.PurgesAccountData)
            return new CloseAccountResult(CloseAccountResultCode.Success, string.Empty);

        var auditEntries = await auditEntryRepo.ExecuteDeleteAsync(e => e.AccountId == accountId);
        var authTokens = await authTokenRepo.ExecuteDeleteAsync(t => t.AccountId == accountId);
        var mfaChallenges = await mfaChallengeRepo.ExecuteDeleteAsync(c =>
            c.AccountId == accountId
        );
        var emailChallenges = await emailVerificationChallengeRepo.ExecuteDeleteAsync(c =>
            c.AccountId == accountId
        );

        logger.LogInformation(
            "Purged account {AccountId} before deleting it: {AuditEntryCount} audit entries, {AuthTokenCount} auth tokens, {MfaChallengeCount} MFA challenges and {EmailVerificationChallengeCount} email verification challenges",
            accountId,
            auditEntries,
            authTokens,
            mfaChallenges,
            emailChallenges
        );
        return new CloseAccountResult(CloseAccountResultCode.Success, string.Empty);
    }

    private CloseAccountResult? Refusal(AccountEntity? account, Guid accountId)
    {
        if (account == null)
        {
            logger.LogWarning("Account with Id {AccountId} not found", accountId);
            return new CloseAccountResult(
                CloseAccountResultCode.AccountNotFoundError,
                $"Account with Id {accountId} not found"
            );
        }

        if (account.IsPlatformAccount)
        {
            logger.LogWarning("Refused closing the platform account {AccountId}", accountId);
            return new CloseAccountResult(
                CloseAccountResultCode.PlatformAccountError,
                "The platform account cannot be deleted"
            );
        }

        return null;
    }
}
