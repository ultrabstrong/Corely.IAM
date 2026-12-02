using Corely.DataAccess.Interfaces.Entities;
using Corely.IAM.Entities;
using Corely.IAM.Users.Entities;

namespace Corely.IAM.OAuthAuthorizationCodes.Entities;

internal class OAuthAuthorizationCodeEntity : IHasCreatedUtc, IAccountOwnedEntity
{
    public const int CODE_TTL_SECONDS = 60;
    public const int CODE_HASH_MAX_LENGTH = 250;

    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid AccountId { get; set; }
    public string OAuthClientId { get; set; } = null!;
    public string RedirectUri { get; set; } = null!;
    public string CodeHash { get; set; } = null!;
    public string CodeChallenge { get; set; } = null!;
    public string Scope { get; set; } = null!;
    public string? Nonce { get; set; }
    public string? Device { get; set; }
    public DateTime AuthenticatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public DateTime? RedeemedUtc { get; set; }
    public Guid? AuthTokenId { get; set; }
    public DateTime CreatedUtc { get; set; }
    public virtual UserEntity User { get; set; } = null!;
}
