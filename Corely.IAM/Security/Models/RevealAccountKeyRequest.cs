using Corely.IAM.Passkeys.Models;
using Corely.IAM.Security.Enums;

namespace Corely.IAM.Security.Models;

public sealed class RevealAccountKeyRequest(
    Guid accountId,
    KeyType keyType,
    string? currentPassword,
    string? secondFactorCode,
    PasskeyAssertion? passkeyAssertion = null
)
{
    public Guid AccountId { get; } = accountId;
    public KeyType KeyType { get; } = keyType;

    internal AccountKeyProof Proof { get; } =
        new(currentPassword, secondFactorCode, passkeyAssertion);
}
