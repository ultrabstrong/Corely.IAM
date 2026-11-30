using Corely.IAM.MfaChallenges.Entities;

namespace Corely.IAM.MfaChallenges.Extensions;

internal static class MfaChallengeEntityExtensions
{
    extension(MfaChallengeEntity? challenge)
    {
        public string? RefusalReasonAt(DateTime utcNow) =>
            challenge == null ? "MFA challenge not found or expired"
            : challenge.CompletedUtc != null ? "MFA challenge already completed"
            : challenge.ExpiresUtc <= utcNow ? "MFA challenge expired"
            : challenge.FailedAttempts >= MfaChallengeEntity.MAX_ATTEMPTS
                ? "MFA challenge max attempts exceeded"
            : null;
    }
}
