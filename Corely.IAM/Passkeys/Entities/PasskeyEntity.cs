using Corely.DataAccess.Interfaces.Entities;

namespace Corely.IAM.Passkeys.Entities;

internal class PasskeyEntity : IHasCreatedUtc
{
    public const string CREDENTIAL_TYPE = "public-key";
    public const int CREDENTIAL_ID_MAX_BYTES = 256;
    public const int CREDENTIAL_ID_MAX_LENGTH = 342;
    public const int PUBLIC_KEY_MAX_LENGTH = 1024;
    public const int TRANSPORTS_MAX_LENGTH = 200;

    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string CredentialId { get; set; } = null!;
    public string PublicKey { get; set; } = null!;
    public int Algorithm { get; set; }
    public long SignCount { get; set; }
    public string Name { get; set; } = null!;
    public bool IsUserVerified { get; set; }
    public string Transports { get; set; } = string.Empty;
    public DateTime? LastUsedUtc { get; set; }
    public DateTime CreatedUtc { get; set; }
}
