using Corely.IAM.Platform.Entities;
using Corely.IAM.Platform.Models;

namespace Corely.IAM.Platform.Mappers;

internal static class PlatformSecuritySettingsMapper
{
    extension(PlatformSecuritySettingsEntity entity)
    {
        public SecurityPolicy ToModel() =>
            new(
                entity.PasswordMinimumLength,
                entity.PasswordMaximumLength,
                entity.RequireUppercase,
                entity.RequireLowercase,
                entity.RequireDigit,
                entity.RequireNonAlphanumeric,
                entity.MaxLoginAttempts,
                entity.LockoutCooldownSeconds,
                entity.AuthTokenTtlSeconds,
                entity.AuthSessionTtlSeconds,
                entity.AuthSessionIdleTimeoutSeconds,
                entity.RefreshReuseGraceSeconds,
                entity.MfaChallengeTimeoutSeconds,
                entity.RecoveryCodeCount,
                entity.ApiKeysEnabled,
                entity.PlatformAccountApiKeysEnabled,
                entity.ApiKeyMaxLifetimeDays,
                ResourceTypeSet.FromStoredValue(entity.ApiKeyResourceTypes),
                entity.RequireVerifiedEmail,
                entity.EmailVerificationTtlSeconds,
                entity.EmailVerificationResendSeconds,
                entity.PasskeyRelyingPartyId,
                entity.PasskeyRelyingPartyName,
                entity.NativeSessionTtlSeconds,
                entity.NativeSessionIdleTimeoutSeconds,
                entity.RecordSessionIpAddress
            );

        public void Apply(SecurityPolicy policy)
        {
            entity.PasswordMinimumLength = policy.PasswordMinimumLength;
            entity.PasswordMaximumLength = policy.PasswordMaximumLength;
            entity.RequireUppercase = policy.RequireUppercase;
            entity.RequireLowercase = policy.RequireLowercase;
            entity.RequireDigit = policy.RequireDigit;
            entity.RequireNonAlphanumeric = policy.RequireNonAlphanumeric;
            entity.MaxLoginAttempts = policy.MaxLoginAttempts;
            entity.LockoutCooldownSeconds = policy.LockoutCooldownSeconds;
            entity.AuthTokenTtlSeconds = policy.AuthTokenTtlSeconds;
            entity.AuthSessionTtlSeconds = policy.AuthSessionTtlSeconds;
            entity.AuthSessionIdleTimeoutSeconds = policy.AuthSessionIdleTimeoutSeconds;
            entity.RefreshReuseGraceSeconds = policy.RefreshReuseGraceSeconds;
            entity.MfaChallengeTimeoutSeconds = policy.MfaChallengeTimeoutSeconds;
            entity.RecoveryCodeCount = policy.RecoveryCodeCount;
            entity.ApiKeysEnabled = policy.ApiKeysEnabled;
            entity.PlatformAccountApiKeysEnabled = policy.PlatformAccountApiKeysEnabled;
            entity.ApiKeyMaxLifetimeDays = policy.ApiKeyMaxLifetimeDays;
            entity.ApiKeyResourceTypes = policy.ApiKeyResourceTypes.ToStoredValue();
            entity.RequireVerifiedEmail = policy.RequireVerifiedEmail;
            entity.EmailVerificationTtlSeconds = policy.EmailVerificationTtlSeconds;
            entity.EmailVerificationResendSeconds = policy.EmailVerificationResendSeconds;
            entity.PasskeyRelyingPartyId = policy.PasskeyRelyingPartyId;
            entity.PasskeyRelyingPartyName = policy.PasskeyRelyingPartyName;
            entity.NativeSessionTtlSeconds = policy.NativeSessionTtlSeconds;
            entity.NativeSessionIdleTimeoutSeconds = policy.NativeSessionIdleTimeoutSeconds;
            entity.RecordSessionIpAddress = policy.RecordSessionIpAddress;
        }
    }

    extension(SecurityPolicy policy)
    {
        public PlatformSecuritySettingsEntity ToEntity()
        {
            var entity = new PlatformSecuritySettingsEntity
            {
                Id = PlatformSecuritySettingsEntity.SINGLE_ROW_ID,
            };
            entity.Apply(policy);
            return entity;
        }
    }
}
