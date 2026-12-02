using Corely.DataAccess;
using Corely.DataAccess.EntityFramework.Configurations;
using Corely.IAM.Platform.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Corely.IAM.Platform.Entities;

internal sealed class PlatformSecuritySettingsEntityConfiguration
    : EntityConfigurationBase<PlatformSecuritySettingsEntity>
{
    public PlatformSecuritySettingsEntityConfiguration(IDbTypes dbTypes)
        : base(dbTypes) { }

    protected override void ConfigureInternal(
        EntityTypeBuilder<PlatformSecuritySettingsEntity> builder
    )
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.PasswordMinimumLength).IsRequired();
        builder.Property(e => e.PasswordMaximumLength).IsRequired();
        builder.Property(e => e.RequireUppercase).IsRequired();
        builder.Property(e => e.RequireLowercase).IsRequired();
        builder.Property(e => e.RequireDigit).IsRequired();
        builder.Property(e => e.RequireNonAlphanumeric).IsRequired();
        builder.Property(e => e.MaxLoginAttempts).IsRequired();
        builder.Property(e => e.LockoutCooldownSeconds).IsRequired();
        builder.Property(e => e.AuthTokenTtlSeconds).IsRequired();
        builder.Property(e => e.AuthSessionTtlSeconds).IsRequired();
        builder.Property(e => e.AuthSessionIdleTimeoutSeconds).IsRequired();
        builder.Property(e => e.RefreshReuseGraceSeconds).IsRequired();
        builder.Property(e => e.MfaChallengeTimeoutSeconds).IsRequired();
        builder.Property(e => e.RecoveryCodeCount).IsRequired();
        builder.Property(e => e.ApiKeysEnabled).IsRequired();
        builder.Property(e => e.PlatformAccountApiKeysEnabled).IsRequired();
        builder.Property(e => e.ApiKeyMaxLifetimeDays).IsRequired();
        builder.Property(e => e.ApiKeyResourceTypes).IsRequired();
        builder.Property(e => e.RequireVerifiedEmail).IsRequired();
        builder.Property(e => e.EmailVerificationTtlSeconds).IsRequired();
        builder.Property(e => e.EmailVerificationResendSeconds).IsRequired();
        builder
            .Property(e => e.PasskeyRelyingPartyId)
            .IsRequired()
            .HasMaxLength(SecurityPolicy.PASSKEY_RELYING_PARTY_ID_MAX_LENGTH)
            .HasDefaultValue(SecurityPolicy.PASSKEY_RELYING_PARTY_ID_DEFAULT);
        builder
            .Property(e => e.PasskeyRelyingPartyName)
            .IsRequired()
            .HasMaxLength(SecurityPolicy.PASSKEY_RELYING_PARTY_NAME_MAX_LENGTH)
            .HasDefaultValue(SecurityPolicy.PASSKEY_RELYING_PARTY_NAME_DEFAULT);
        builder
            .Property(e => e.NativeSessionTtlSeconds)
            .IsRequired()
            .HasDefaultValue(SecurityPolicy.NATIVE_SESSION_TTL_SECONDS_DEFAULT);
        builder
            .Property(e => e.NativeSessionIdleTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(SecurityPolicy.NATIVE_SESSION_IDLE_TIMEOUT_SECONDS_DEFAULT);
        builder
            .Property(e => e.RecordSessionIpAddress)
            .IsRequired()
            .HasDefaultValue(SecurityPolicy.RECORD_SESSION_IP_ADDRESS_DEFAULT);
    }
}
