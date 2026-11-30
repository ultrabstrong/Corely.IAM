using Corely.IAM.Models;
using Corely.IAM.Users.Enums;

namespace Corely.IAM.UnitTests.Models;

public class SecondFactorsTests
{
    [Theory]
    [InlineData(false, false, null, null)]
    [InlineData(true, false, null, SecondFactor.Totp)]
    [InlineData(false, true, null, SecondFactor.Passkey)]
    [InlineData(true, true, null, SecondFactor.Passkey)]
    [InlineData(true, true, SecondFactor.Totp, SecondFactor.Totp)]
    [InlineData(true, true, SecondFactor.Passkey, SecondFactor.Passkey)]
    [InlineData(false, true, SecondFactor.Totp, SecondFactor.Passkey)]
    [InlineData(true, false, SecondFactor.Passkey, SecondFactor.Totp)]
    public void First_IsThePreferredFactorTheUserHas_ElseAPasskey(
        bool totp,
        bool passkey,
        SecondFactor? preferred,
        SecondFactor? expected
    )
    {
        Assert.Equal(expected, new SecondFactors(totp, passkey, preferred).First);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    public void HasBoth_IsTrue_OnlyWithBothFactors(bool totp, bool passkey, bool expected)
    {
        Assert.Equal(expected, new SecondFactors(totp, passkey, null).HasBoth);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public void Any_IsTrue_WhenTheUserHasEitherFactor(bool totp, bool passkey, bool expected)
    {
        Assert.Equal(expected, new SecondFactors(totp, passkey, null).Any);
    }
}
