using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Accounts.Entities;
using Corely.IAM.Accounts.Mappers;
using Corely.IAM.ApiKeys.Entities;
using Corely.IAM.ApiKeys.Enums;
using Corely.IAM.ApiKeys.Mappers;
using Corely.IAM.ApiKeys.Models;
using Corely.IAM.Platform.Providers;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Mappers;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.Security.Hashing.Factories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.ApiKeys.Providers;

internal class ApiKeyAuthenticationProvider(
    IRepo<ApiKeyEntity> apiKeyRepo,
    IRepo<ApiKeySecretEntity> secretRepo,
    ISessionTokenProvider sessionTokenProvider,
    ISecurityPolicyProvider securityPolicyProvider,
    IHashProviderFactory hashProviderFactory,
    ILogger<ApiKeyAuthenticationProvider> logger,
    TimeProvider timeProvider
) : IApiKeyAuthenticationProvider
{
    public async Task<ApiKeyAuthTokenResult> GetApiKeyAuthTokenAsync(
        GetApiKeyAuthTokenRequest request
    )
    {
        var policy = await securityPolicyProvider.GetPolicyAsync();
        if (
            !policy.ApiKeysEnabled || !ApiKeyCredential.TryParse(request.ApiKey, out var credential)
        )
            return Invalid("API keys are disabled or the key is malformed");

        var secret = await secretRepo.GetAsync(
            s => s.Prefix == credential.Prefix,
            include: q =>
                q.Include(s => s.ApiKey!)
                        .ThenInclude(k => k.Account!)
                            .ThenInclude(a => a.AsymmetricKeys)
        );
        if (secret?.ApiKey?.Account is not { } account)
            return Invalid("No API key has the prefix");

        var key = secret.ApiKey;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (!policy.AllowsApiKeysIn(account.IsPlatformAccount))
            return Invalid($"API keys are disabled for the platform account, key {key.Id}");

        if (key.LockedUtc is { } lockedUtc)
        {
            if (lockedUtc.AddSeconds(policy.LockoutCooldownSeconds) > now)
                return Invalid($"API key {key.Id} is locked out");

            key.LockedUtc = null;
            key.FailedLoginsSinceLastSuccess = 0;
        }

        if (secret.ExpiresUtc <= now)
            return Invalid($"The {secret.Slot} secret of API key {key.Id} has expired");

        if (!secret.SecretHash.ToHashedValue(hashProviderFactory).Verify(credential.Secret))
        {
            key.FailedLoginsSinceLastSuccess++;
            key.TotalFailedLogins++;
            key.LastFailedLoginUtc = now;
            if (key.FailedLoginsSinceLastSuccess >= policy.MaxLoginAttempts)
                key.LockedUtc = now;
            await apiKeyRepo.UpdateAsync(key);
            return Invalid($"Wrong secret for API key {key.Id}");
        }

        key.TotalSuccessfulLogins++;
        key.FailedLoginsSinceLastSuccess = 0;
        key.LastSuccessfulLoginUtc = now;
        await apiKeyRepo.UpdateAsync(key);
        secret.LastUsedUtc = now;
        await secretRepo.UpdateAsync(secret);

        await sessionTokenProvider.RevokeActiveAsync(t =>
            t.ApiKeyId == key.Id && t.DeviceId == request.DeviceId
        );

        return await IssueAsync(
            key,
            account,
            secret.Slot,
            request.DeviceId,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            now
        );
    }

    public async Task<ApiKeyAuthTokenResult> ValidateApiKeyAuthTokenAsync(string authToken)
    {
        var claims = sessionTokenProvider.ReadClaims(authToken, out _);
        if (
            claims?.PrincipalType != TokenPrincipalType.ApiKey
            || !await sessionTokenProvider.IsActiveAsync(claims)
            || !(await securityPolicyProvider.GetPolicyAsync()).ApiKeysEnabled
        )
            return ApiKeyAuthTokenResult.Failed(ApiKeyAuthTokenResultCode.TokenValidationFailed);

        var key = await LoadKeyAsync(claims.SubjectId);
        if (
            key?.Account is not { } account
            || !sessionTokenProvider.IsSignedBy(
                authToken,
                account.AsymmetricKeys.TrustedVersions(KeyUsedFor.Signature)
            )
        )
            return ApiKeyAuthTokenResult.Failed(ApiKeyAuthTokenResultCode.TokenValidationFailed);

        return new(
            ApiKeyAuthTokenResultCode.Success,
            authToken,
            claims.TokenId,
            key.ToModel(),
            account.ToModel(),
            claims.DeviceId,
            null,
            null
        );
    }

    public async Task<ApiKeyAuthTokenResult> RenewApiKeyAuthTokenAsync(SessionTokenRenewal renewal)
    {
        if (
            renewal.Code != SessionTokenRenewalCode.Ready
            || renewal.Token?.ApiKeyId is not { } keyId
        )
            return ApiKeyAuthTokenResult.Failed(
                renewal.Code switch
                {
                    SessionTokenRenewalCode.SessionExpired =>
                        ApiKeyAuthTokenResultCode.SessionExpiredError,
                    SessionTokenRenewalCode.AlreadyRotated =>
                        ApiKeyAuthTokenResultCode.RefreshTokenAlreadyRotatedError,
                    SessionTokenRenewalCode.Reused =>
                        ApiKeyAuthTokenResultCode.RefreshTokenReusedError,
                    _ => ApiKeyAuthTokenResultCode.TokenValidationFailed,
                }
            );

        var token = renewal.Token;
        var policy = await securityPolicyProvider.GetPolicyAsync();
        if (!policy.ApiKeysEnabled)
            return ApiKeyAuthTokenResult.Failed(ApiKeyAuthTokenResultCode.TokenValidationFailed);

        var key = await LoadKeyAsync(keyId);
        var secret = key?.Secrets?.FirstOrDefault(s => s.Slot == token.Slot);
        if (secret == null || secret.ExpiresUtc <= timeProvider.GetUtcNow().UtcDateTime)
        {
            await sessionTokenProvider.EndAsync(token);
            return ApiKeyAuthTokenResult.Failed(ApiKeyAuthTokenResultCode.SessionExpiredError);
        }

        if (key!.Account is not { } account || !policy.AllowsApiKeysIn(account.IsPlatformAccount))
            return ApiKeyAuthTokenResult.Failed(ApiKeyAuthTokenResultCode.TokenValidationFailed);

        var renewedTokenId = Guid.CreateVersion7();
        var renewed = await IssueAsync(
            key,
            account,
            secret.Slot,
            token.DeviceId,
            renewedTokenId,
            token.SessionId,
            token.SessionStartedUtc,
            token
        );
        if (
            renewed.ResultCode == ApiKeyAuthTokenResultCode.Success
            && !await sessionTokenProvider.ClaimReplacementAsync(token, renewedTokenId)
        )
            return ApiKeyAuthTokenResult.Failed(
                ApiKeyAuthTokenResultCode.RefreshTokenAlreadyRotatedError
            );

        return renewed;
    }

    public async Task<bool> RevokeApiKeyAuthTokenByIdAsync(Guid apiKeyId, Guid tokenId) =>
        await sessionTokenProvider.RevokeActiveAsync(t => t.Id == tokenId && t.ApiKeyId == apiKeyId)
        > 0;

    public async Task RevokeAllApiKeyAuthTokensAsync(Guid apiKeyId) =>
        await sessionTokenProvider.RevokeActiveAsync(t => t.ApiKeyId == apiKeyId);

    public async Task RevokeApiKeySlotAuthTokensAsync(Guid apiKeyId, ApiKeySlot slot) =>
        await sessionTokenProvider.RevokeActiveAsync(t => t.ApiKeyId == apiKeyId && t.Slot == slot);

    private ApiKeyAuthTokenResult Invalid(string reason)
    {
        logger.LogInformation("API key sign in refused: {Reason}", reason);
        return ApiKeyAuthTokenResult.Failed(ApiKeyAuthTokenResultCode.InvalidApiKeyError);
    }

    private async Task<ApiKeyEntity?> LoadKeyAsync(Guid apiKeyId) =>
        await apiKeyRepo.GetAsync(
            k => k.Id == apiKeyId,
            include: q =>
                q.Include(k => k.Secrets)
                    .Include(k => k.Account!)
                        .ThenInclude(a => a.AsymmetricKeys)
        );

    private async Task<ApiKeyAuthTokenResult> IssueAsync(
        ApiKeyEntity key,
        AccountEntity account,
        ApiKeySlot slot,
        string deviceId,
        Guid tokenId,
        Guid sessionId,
        DateTime sessionStartedUtc,
        AuthTokenEntity? replacing = null
    )
    {
        var signatureKey = account.AsymmetricKeys.CurrentVersion(KeyUsedFor.Signature);
        if (signatureKey == null)
            return Invalid($"Account {account.Id} has no signature key");

        var issued = await sessionTokenProvider.IssueAsync(
            new SessionTokenSubject(
                TokenPrincipalType.ApiKey,
                key.Id,
                signatureKey,
                deviceId,
                [account.Id],
                account.Id,
                slot
            ),
            tokenId,
            sessionId,
            sessionStartedUtc,
            replacing
        );

        return new(
            ApiKeyAuthTokenResultCode.Success,
            issued.Token,
            issued.TokenId,
            key.ToModel(),
            account.ToModel(),
            deviceId,
            issued.RefreshToken,
            issued.RefreshExpiresUtc
        );
    }
}
