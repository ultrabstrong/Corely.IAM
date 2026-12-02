using Corely.IAM.Passkeys.Models;
using Corely.IAM.Platform.Models;
using FluentValidation;

namespace Corely.IAM.Platform.Validators;

internal class SecurityPolicyValidator : AbstractValidator<SecurityPolicy>
{
    public SecurityPolicyValidator()
    {
        RuleFor(m => m.PasswordMinimumLength)
            .InclusiveBetween(
                SecurityPolicy.PASSWORD_MINIMUM_LENGTH_MIN,
                SecurityPolicy.PASSWORD_MINIMUM_LENGTH_MAX
            );
        RuleFor(m => m.PasswordMaximumLength)
            .InclusiveBetween(
                SecurityPolicy.PASSWORD_MAXIMUM_LENGTH_MIN,
                SecurityPolicy.PASSWORD_MAXIMUM_LENGTH_MAX
            );
        RuleFor(m => m.MaxLoginAttempts)
            .InclusiveBetween(
                SecurityPolicy.MAX_LOGIN_ATTEMPTS_MIN,
                SecurityPolicy.MAX_LOGIN_ATTEMPTS_MAX
            );
        RuleFor(m => m.LockoutCooldownSeconds)
            .InclusiveBetween(
                SecurityPolicy.LOCKOUT_COOLDOWN_SECONDS_MIN,
                SecurityPolicy.LOCKOUT_COOLDOWN_SECONDS_MAX
            );
        RuleFor(m => m.AuthTokenTtlSeconds)
            .InclusiveBetween(
                SecurityPolicy.AUTH_TOKEN_TTL_SECONDS_MIN,
                SecurityPolicy.AUTH_TOKEN_TTL_SECONDS_MAX
            );
        RuleFor(m => m.AuthSessionTtlSeconds)
            .InclusiveBetween(
                SecurityPolicy.AUTH_SESSION_TTL_SECONDS_MIN,
                SecurityPolicy.AUTH_SESSION_TTL_SECONDS_MAX
            );
        RuleFor(m => m.AuthTokenTtlSeconds)
            .LessThanOrEqualTo(m => m.AuthSessionTtlSeconds)
            .WithMessage("The sign in token lifetime cannot exceed the session lifetime");
        RuleFor(m => m.AuthSessionIdleTimeoutSeconds)
            .InclusiveBetween(
                SecurityPolicy.AUTH_SESSION_IDLE_TIMEOUT_SECONDS_MIN,
                SecurityPolicy.AUTH_SESSION_IDLE_TIMEOUT_SECONDS_MAX
            );
        RuleFor(m => m.AuthTokenTtlSeconds)
            .LessThanOrEqualTo(m => m.AuthSessionIdleTimeoutSeconds)
            .WithMessage("The sign in token lifetime cannot exceed the idle timeout");
        RuleFor(m => m.NativeSessionTtlSeconds)
            .InclusiveBetween(
                SecurityPolicy.NATIVE_SESSION_TTL_SECONDS_MIN,
                SecurityPolicy.NATIVE_SESSION_TTL_SECONDS_MAX
            );
        RuleFor(m => m.NativeSessionIdleTimeoutSeconds)
            .InclusiveBetween(
                SecurityPolicy.NATIVE_SESSION_IDLE_TIMEOUT_SECONDS_MIN,
                SecurityPolicy.NATIVE_SESSION_IDLE_TIMEOUT_SECONDS_MAX
            );
        RuleFor(m => m.NativeSessionIdleTimeoutSeconds)
            .LessThanOrEqualTo(m => m.NativeSessionTtlSeconds)
            .WithMessage(
                "The native app idle timeout cannot exceed the native app session lifetime"
            );
        RuleFor(m => m.AuthTokenTtlSeconds)
            .LessThanOrEqualTo(m => m.NativeSessionIdleTimeoutSeconds)
            .WithMessage("The sign in token lifetime cannot exceed the native app idle timeout");
        RuleFor(m => m.RefreshReuseGraceSeconds)
            .InclusiveBetween(
                SecurityPolicy.REFRESH_REUSE_GRACE_SECONDS_MIN,
                SecurityPolicy.REFRESH_REUSE_GRACE_SECONDS_MAX
            );
        RuleFor(m => m.MfaChallengeTimeoutSeconds)
            .InclusiveBetween(
                SecurityPolicy.MFA_CHALLENGE_TIMEOUT_SECONDS_MIN,
                SecurityPolicy.MFA_CHALLENGE_TIMEOUT_SECONDS_MAX
            );
        RuleFor(m => m.ApiKeyMaxLifetimeDays)
            .InclusiveBetween(
                SecurityPolicy.API_KEY_MAX_LIFETIME_DAYS_MIN,
                SecurityPolicy.API_KEY_MAX_LIFETIME_DAYS_MAX
            );
        RuleFor(m => m.ApiKeyResourceTypes).NotNull();
        RuleFor(m => m.RecoveryCodeCount)
            .InclusiveBetween(
                SecurityPolicy.RECOVERY_CODE_COUNT_MIN,
                SecurityPolicy.RECOVERY_CODE_COUNT_MAX
            );
        RuleFor(m => m.EmailVerificationTtlSeconds)
            .InclusiveBetween(
                SecurityPolicy.EMAIL_VERIFICATION_TTL_SECONDS_MIN,
                SecurityPolicy.EMAIL_VERIFICATION_TTL_SECONDS_MAX
            );
        RuleFor(m => m.EmailVerificationResendSeconds)
            .InclusiveBetween(
                SecurityPolicy.EMAIL_VERIFICATION_RESEND_SECONDS_MIN,
                SecurityPolicy.EMAIL_VERIFICATION_RESEND_SECONDS_MAX
            );
        RuleFor(m => m.PasskeyRelyingPartyId)
            .NotNull()
            .MaximumLength(SecurityPolicy.PASSKEY_RELYING_PARTY_ID_MAX_LENGTH)
            .Must(id => string.IsNullOrWhiteSpace(id) || PasskeyRelyingParty.IsValidId(id))
            .WithMessage(
                "The passkey relying party id must be a host name, such as example.com, with no scheme, port or path"
            );
        RuleFor(m => m.PasskeyRelyingPartyName)
            .NotNull()
            .MaximumLength(SecurityPolicy.PASSKEY_RELYING_PARTY_NAME_MAX_LENGTH);
        RuleFor(m => m.PasskeyRelyingPartyName)
            .NotEmpty()
            .When(m => m.AllowsPasskeys)
            .WithMessage("The passkey relying party name is required with a relying party id");
    }
}
