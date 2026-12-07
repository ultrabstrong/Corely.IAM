using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Platform.Providers;
using Corely.IAM.Security.Providers;
using Corely.IAM.TotpAuths.Entities;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.TotpAuths.Providers;
using Corely.Security.Encryption.Factories;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.TotpAuths.Processors;

internal class TotpAuthProcessor(
    IRepo<TotpAuthEntity> totpAuthRepo,
    ITotpProvider totpProvider,
    ISecurityConfigurationProvider securityConfigProvider,
    ISymmetricEncryptionProviderFactory encryptionProviderFactory,
    ISecurityPolicyProvider securityPolicyProvider,
    TimeProvider timeProvider,
    ILogger<TotpAuthProcessor> logger
) : ITotpAuthProcessor
{
    public async Task<EnableTotpResult> EnableTotpAsync(
        Guid userId,
        string issuer,
        string userLabel
    )
    {
        var existing = await totpAuthRepo.GetAsync(e => e.UserId == userId);
        if (existing is { IsEnabled: true })
        {
            return new EnableTotpResult(
                EnableTotpResultCode.AlreadyEnabledError,
                "TOTP is already enabled",
                null,
                null,
                null
            );
        }

        var secret = totpProvider.GenerateSecret();
        var setupUri = totpProvider.GenerateSetupUri(secret, issuer, userLabel);
        var encryptedSecret = EncryptWithSystemKey(secret);

        if (existing != null)
        {
            existing.EncryptedSecret = encryptedSecret;
            existing.IsEnabled = false;
            existing.LastUsedTimeStep = null;
            await totpAuthRepo.UpdateAsync(existing);
        }
        else
        {
            await totpAuthRepo.CreateAsync(
                new TotpAuthEntity
                {
                    Id = Guid.CreateVersion7(),
                    UserId = userId,
                    EncryptedSecret = encryptedSecret,
                    IsEnabled = false,
                }
            );
        }

        logger.LogDebug("TOTP setup initiated for UserId {UserId}", userId);

        return new EnableTotpResult(
            EnableTotpResultCode.Success,
            string.Empty,
            secret,
            setupUri,
            null
        );
    }

    public async Task<ConfirmTotpResult> ConfirmTotpAsync(Guid userId, string code)
    {
        var totpAuth = await totpAuthRepo.GetAsync(e => e.UserId == userId);
        if (totpAuth == null)
        {
            return new ConfirmTotpResult(
                ConfirmTotpResultCode.NotFoundError,
                "No TOTP setup found"
            );
        }

        if (totpAuth.IsEnabled)
        {
            return new ConfirmTotpResult(
                ConfirmTotpResultCode.AlreadyEnabledError,
                "TOTP is already enabled"
            );
        }

        if (!await AcceptsCodeAsync(totpAuth, code))
        {
            return new ConfirmTotpResult(
                ConfirmTotpResultCode.InvalidCodeError,
                "Invalid TOTP code"
            );
        }

        await totpAuthRepo.ExecuteUpdateAsync(
            t => t.Id == totpAuth.Id,
            u => u.SetProperty(t => t.IsEnabled, true)
        );

        logger.LogDebug("TOTP confirmed and enabled for UserId {UserId}", userId);

        return new ConfirmTotpResult(ConfirmTotpResultCode.Success, string.Empty);
    }

    public async Task<DisableTotpResult> DisableTotpAsync(Guid userId, string code)
    {
        var totpAuth = await totpAuthRepo.GetAsync(e => e.UserId == userId);
        if (totpAuth is not { IsEnabled: true })
        {
            return new DisableTotpResult(
                DisableTotpResultCode.NotFoundError,
                "TOTP is not enabled"
            );
        }

        if (!await AcceptsCodeAsync(totpAuth, code))
        {
            return new DisableTotpResult(
                DisableTotpResultCode.InvalidCodeError,
                "Invalid TOTP code"
            );
        }

        await totpAuthRepo.DeleteAsync(totpAuth);

        logger.LogDebug("TOTP disabled for UserId {UserId}", userId);

        return new DisableTotpResult(DisableTotpResultCode.Success, string.Empty);
    }

    public async Task<bool> VerifyTotpCodeAsync(Guid userId, string code)
    {
        var totpAuth = await totpAuthRepo.GetAsync(e => e.UserId == userId);
        return totpAuth is { IsEnabled: true } && await AcceptsCodeAsync(totpAuth, code);
    }

    public async Task<bool> IsTotpEnabledAsync(Guid userId)
    {
        var totpAuth = await totpAuthRepo.GetAsync(e => e.UserId == userId);
        return totpAuth is { IsEnabled: true };
    }

    private async Task<bool> AcceptsCodeAsync(TotpAuthEntity totpAuth, string code)
    {
        var policy = await securityPolicyProvider.GetPolicyAsync();
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (
            totpAuth.LockedUtc is { } lockedUtc
            && lockedUtc.AddSeconds(policy.LockoutCooldownSeconds) <= now
        )
        {
            await totpAuthRepo.ExecuteUpdateAsync(
                t => t.Id == totpAuth.Id && t.LockedUtc == lockedUtc,
                u =>
                    u.SetProperty(t => t.LockedUtc, (DateTime?)null)
                        .SetProperty(t => t.FailedCodesSinceLastSuccess, 0)
            );
        }

        var reserved =
            await totpAuthRepo.ExecuteUpdateAsync(
                t =>
                    t.Id == totpAuth.Id
                    && t.LockedUtc == null
                    && t.FailedCodesSinceLastSuccess < policy.MaxLoginAttempts,
                u =>
                    u.SetProperty(
                        t => t.FailedCodesSinceLastSuccess,
                        t => t.FailedCodesSinceLastSuccess + 1
                    )
            ) > 0;
        if (!reserved)
        {
            await LockWhenSpentAsync(totpAuth.Id, policy.MaxLoginAttempts, now);
            logger.LogInformation(
                "TOTP codes for UserId {UserId} are locked out after repeated wrong codes",
                totpAuth.UserId
            );
            return false;
        }

        var timeStep = totpProvider.TimeStepOf(
            DecryptWithSystemKey(totpAuth.EncryptedSecret),
            code
        );
        var accepted =
            timeStep is { } step
            && await totpAuthRepo.ExecuteUpdateAsync(
                t =>
                    t.Id == totpAuth.Id
                    && (t.LastUsedTimeStep == null || t.LastUsedTimeStep < step),
                u =>
                    u.SetProperty(t => t.LastUsedTimeStep, step)
                        .SetProperty(t => t.FailedCodesSinceLastSuccess, 0)
            ) > 0;
        if (accepted)
            return true;

        await LockWhenSpentAsync(totpAuth.Id, policy.MaxLoginAttempts, now);
        return false;
    }

    private Task<int> LockWhenSpentAsync(Guid totpAuthId, int maxAttempts, DateTime now) =>
        totpAuthRepo.ExecuteUpdateAsync(
            t =>
                t.Id == totpAuthId
                && t.LockedUtc == null
                && t.FailedCodesSinceLastSuccess >= maxAttempts,
            u => u.SetProperty(t => t.LockedUtc, now)
        );

    private string EncryptWithSystemKey(string plaintext)
    {
        var systemKeyProvider = securityConfigProvider.GetSystemSymmetricKey();
        return encryptionProviderFactory.GetDefaultProvider().Encrypt(plaintext, systemKeyProvider);
    }

    private string DecryptWithSystemKey(string encryptedValue)
    {
        var systemKeyProvider = securityConfigProvider.GetSystemSymmetricKey();
        return encryptionProviderFactory
            .GetProviderForDecrypting(encryptedValue)
            .Decrypt(encryptedValue, systemKeyProvider);
    }
}
