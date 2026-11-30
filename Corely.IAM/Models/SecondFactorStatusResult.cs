using Corely.IAM.Users.Enums;

namespace Corely.IAM.Models;

public enum SecondFactorStatusResultCode
{
    Success,
    UnauthorizedError,
}

public record SecondFactorStatusResult(
    SecondFactorStatusResultCode ResultCode,
    string Message,
    bool TotpEnabled,
    int PasskeyCount,
    SecondFactor? PreferredSecondFactor,
    int RemainingRecoveryCodes,
    bool PasskeysAvailable
)
{
    public SecondFactors SecondFactors => new(TotpEnabled, PasskeyCount > 0, PreferredSecondFactor);
}
