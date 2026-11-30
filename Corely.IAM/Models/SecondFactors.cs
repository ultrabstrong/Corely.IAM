using Corely.IAM.Users.Enums;

namespace Corely.IAM.Models;

public record SecondFactors(bool Totp, bool Passkey, SecondFactor? Preferred)
{
    public static SecondFactors None { get; } = new(false, false, null);

    public bool Any => Totp || Passkey;

    public bool HasBoth => Totp && Passkey;

    public SecondFactor? First =>
        Preferred == SecondFactor.Totp && Totp ? SecondFactor.Totp
        : Passkey ? SecondFactor.Passkey
        : Totp ? SecondFactor.Totp
        : null;
}
