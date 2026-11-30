using Corely.IAM.Passkeys.Models;
using Corely.IAM.Security.Models;

namespace Corely.IAM.TotpAuths.Models;

public record EnableTotpRequest(
    string? SecondFactorCode = null,
    PasskeyAssertion? PasskeyAssertion = null
)
{
    internal SecondFactorProof SecondFactor => new(SecondFactorCode, PasskeyAssertion);
}
