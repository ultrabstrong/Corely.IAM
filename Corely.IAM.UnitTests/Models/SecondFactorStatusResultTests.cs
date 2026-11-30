using Corely.IAM.Models;
using Corely.IAM.Users.Enums;

namespace Corely.IAM.UnitTests.Models;

public class SecondFactorStatusResultTests
{
    [Theory]
    [InlineData(true, 0, false)]
    [InlineData(false, 2, true)]
    public void SecondFactors_AreTheFactorsTheStatusReports(
        bool totpEnabled,
        int passkeyCount,
        bool passkey
    )
    {
        var status = new SecondFactorStatusResult(
            SecondFactorStatusResultCode.Success,
            string.Empty,
            totpEnabled,
            passkeyCount,
            SecondFactor.Totp,
            0,
            true
        );

        Assert.Equal(
            new SecondFactors(totpEnabled, passkey, SecondFactor.Totp),
            status.SecondFactors
        );
    }
}
