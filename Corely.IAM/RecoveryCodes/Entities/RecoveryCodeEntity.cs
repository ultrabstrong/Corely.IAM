using Corely.DataAccess.Interfaces.Entities;

namespace Corely.IAM.RecoveryCodes.Entities;

internal class RecoveryCodeEntity : IHasCreatedUtc
{
    public const int CODE_LENGTH = 8;
    public const int CODE_HASH_MAX_LENGTH = 250;

    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string CodeHash { get; set; } = null!;
    public DateTime? UsedUtc { get; set; }
    public DateTime CreatedUtc { get; set; }
}
