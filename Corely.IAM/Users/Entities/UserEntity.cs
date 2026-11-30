using Corely.DataAccess.Interfaces.Entities;
using Corely.IAM.Accounts.Entities;
using Corely.IAM.BasicAuths.Entities;
using Corely.IAM.FederatedIdentities.Entities;
using Corely.IAM.Groups.Entities;
using Corely.IAM.Roles.Entities;
using Corely.IAM.Security.Entities;
using Corely.IAM.TotpAuths.Entities;
using Corely.IAM.Users.Enums;

namespace Corely.IAM.Users.Entities;

internal class UserEntity : IHasCreatedUtc, IHasModifiedUtc
{
    public const int WEBAUTHN_USER_HANDLE_BYTES = 32;
    public const int WEBAUTHN_USER_HANDLE_MAX_LENGTH = 64;

    public Guid Id { get; set; }
    public string Username { get; set; } = null!;
    public string Email { get; set; } = null!;
    public DateTime? EmailVerifiedUtc { get; set; }
    public DateTime? LockedUtc { get; set; }
    public int TotalSuccessfulLogins { get; set; }
    public DateTime? LastSuccessfulLoginUtc { get; set; }
    public int FailedLoginsSinceLastSuccess { get; set; }
    public int TotalFailedLogins { get; set; }
    public DateTime? LastFailedLoginUtc { get; set; }
    public string? WebAuthnUserHandle { get; set; }
    public SecondFactor? PreferredSecondFactor { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? ModifiedUtc { get; set; }
    public virtual BasicAuthEntity? BasicAuth { get; set; }
    public virtual TotpAuthEntity? TotpAuth { get; set; }
    public virtual ICollection<FederatedIdentityEntity>? FederatedIdentities { get; set; }
    public virtual ICollection<AccountEntity>? Accounts { get; set; }
    public virtual ICollection<GroupEntity>? Groups { get; set; }
    public virtual ICollection<RoleEntity>? Roles { get; set; }
    public virtual ICollection<UserSymmetricKeyEntity>? SymmetricKeys { get; init; }
    public virtual ICollection<UserAsymmetricKeyEntity>? AsymmetricKeys { get; init; }
    public virtual ICollection<AuthTokenEntity>? AuthTokens { get; init; }
}
