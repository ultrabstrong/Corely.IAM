using Corely.IAM.Passkeys.Models;
using Corely.IAM.Security.Models;

namespace Corely.IAM.Models;

public record DeregisterPasskeyRequest(
    Guid PasskeyId,
    string? SecondFactorCode = null,
    PasskeyAssertion? PasskeyAssertion = null
)
{
    internal SecondFactorProof SecondFactor => new(SecondFactorCode, PasskeyAssertion);
}
