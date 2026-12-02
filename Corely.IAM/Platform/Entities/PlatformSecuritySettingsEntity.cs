using Corely.DataAccess.Interfaces.Entities;

namespace Corely.IAM.Platform.Entities;

internal class PlatformSecuritySettingsEntity : IHasCreatedUtc, IHasModifiedUtc
{
    public const int SINGLE_ROW_ID = 1;

    public int Id { get; set; }
    public int PasswordMinimumLength { get; set; }
    public int PasswordMaximumLength { get; set; }
    public bool RequireUppercase { get; set; }
    public bool RequireLowercase { get; set; }
    public bool RequireDigit { get; set; }
    public bool RequireNonAlphanumeric { get; set; }
    public int MaxLoginAttempts { get; set; }
    public int LockoutCooldownSeconds { get; set; }
    public int AuthTokenTtlSeconds { get; set; }
    public int AuthSessionTtlSeconds { get; set; }
    public int AuthSessionIdleTimeoutSeconds { get; set; }
    public int RefreshReuseGraceSeconds { get; set; }
    public int MfaChallengeTimeoutSeconds { get; set; }
    public int RecoveryCodeCount { get; set; }
    public bool ApiKeysEnabled { get; set; }
    public bool PlatformAccountApiKeysEnabled { get; set; }
    public int ApiKeyMaxLifetimeDays { get; set; }
    public string ApiKeyResourceTypes { get; set; } = string.Empty;
    public bool RequireVerifiedEmail { get; set; }
    public int EmailVerificationTtlSeconds { get; set; }
    public int EmailVerificationResendSeconds { get; set; }
    public string PasskeyRelyingPartyId { get; set; } = string.Empty;
    public string PasskeyRelyingPartyName { get; set; } = string.Empty;
    public int NativeSessionTtlSeconds { get; set; }
    public int NativeSessionIdleTimeoutSeconds { get; set; }
    public bool RecordSessionIpAddress { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? ModifiedUtc { get; set; }
}
