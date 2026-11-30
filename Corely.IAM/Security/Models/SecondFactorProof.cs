using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.Security.Models;

internal sealed record SecondFactorProof(string? Code, PasskeyAssertion? PasskeyAssertion)
{
    public bool IsEmpty => string.IsNullOrWhiteSpace(Code) && PasskeyAssertion is null;
}
