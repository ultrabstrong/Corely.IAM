using Corely.IAM.MfaChallenges.Entities;
using Corely.IAM.MfaChallenges.Extensions;

namespace Corely.IAM.UnitTests.MfaChallenges.Extensions;

public class MfaChallengeEntityExtensionsTests
{
    private static readonly DateTime _utcNow = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static MfaChallengeEntity Challenge() =>
        new()
        {
            ChallengeToken = "token",
            DeviceId = "device",
            ExpiresUtc = _utcNow.AddMinutes(5),
        };

    [Fact]
    public void RefusalReasonAt_IsNull_ForAPendingChallenge() =>
        Assert.Null(Challenge().RefusalReasonAt(_utcNow));

    [Fact]
    public void RefusalReasonAt_NamesAMissingChallenge() =>
        Assert.Equal(
            "MFA challenge not found or expired",
            ((MfaChallengeEntity?)null).RefusalReasonAt(_utcNow)
        );

    [Fact]
    public void RefusalReasonAt_NamesACompletedChallenge()
    {
        var challenge = Challenge();
        challenge.CompletedUtc = _utcNow.AddMinutes(-1);

        Assert.Equal("MFA challenge already completed", challenge.RefusalReasonAt(_utcNow));
    }

    [Fact]
    public void RefusalReasonAt_NamesAnExpiredChallenge_AtItsExpiry()
    {
        var challenge = Challenge();
        challenge.ExpiresUtc = _utcNow;

        Assert.Equal("MFA challenge expired", challenge.RefusalReasonAt(_utcNow));
    }

    [Fact]
    public void RefusalReasonAt_NamesAChallengeOutOfAttempts()
    {
        var challenge = Challenge();
        challenge.FailedAttempts = MfaChallengeEntity.MAX_ATTEMPTS;

        Assert.Equal("MFA challenge max attempts exceeded", challenge.RefusalReasonAt(_utcNow));
    }
}
