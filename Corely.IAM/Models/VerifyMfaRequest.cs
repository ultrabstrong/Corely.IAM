using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.Models;

public record VerifyMfaRequest(
    string MfaChallengeToken,
    string? Code,
    PasskeyAssertion? PasskeyAssertion = null
);
