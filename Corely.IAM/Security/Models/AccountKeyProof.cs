using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.Security.Models;

public sealed class AccountKeyProof(
    string? currentPassword,
    string? secondFactorCode,
    PasskeyAssertion? passkeyAssertion = null
)
{
    internal string? CurrentPassword { get; } = currentPassword;
    internal SecondFactorProof SecondFactor { get; } = new(secondFactorCode, passkeyAssertion);
}
