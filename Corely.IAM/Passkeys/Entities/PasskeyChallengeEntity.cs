using Corely.DataAccess.Interfaces.Entities;
using Corely.IAM.Passkeys.Enums;

namespace Corely.IAM.Passkeys.Entities;

internal class PasskeyChallengeEntity : IHasCreatedUtc
{
    public const int CHALLENGE_BYTES = 32;
    public const int CHALLENGE_MAX_LENGTH = 64;

    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public PasskeyChallengePurpose Purpose { get; set; }
    public string Challenge { get; set; } = null!;
    public Guid? MfaChallengeId { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public DateTime? UsedUtc { get; set; }
    public DateTime CreatedUtc { get; set; }
}
