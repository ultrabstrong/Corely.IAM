using Corely.IAM.Models;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Models.Extensions;

namespace Corely.IAM.UnitTests.Security.Models.Extensions;

public class ReauthenticationResultCodeExtensionsTests
{
    private static readonly ReauthenticationResultCode[] _identityOnlyCodes =
    [
        ReauthenticationResultCode.FederatedSignInRequiredError,
        ReauthenticationResultCode.NoReauthenticationMethodError,
    ];

    [Fact]
    public void ToCompromiseAccountKeyResultCode_MapsEveryValue_ToTheCodeOfTheSameName()
    {
        foreach (var value in Enum.GetValues<ReauthenticationResultCode>())
        {
            Assert.Equal(value.ToString(), value.ToCompromiseAccountKeyResultCode().ToString());
        }
    }

    [Fact]
    public void ToModifyResultCode_MapsEveryValue_ToTheCodeOfTheSameName()
    {
        foreach (var value in Enum.GetValues<ReauthenticationResultCode>())
        {
            Assert.Equal(value.ToString(), value.ToModifyResultCode().ToString());
        }
    }

    [Fact]
    public void ToRevealAccountKeyResultCode_MapsEveryValue_ToTheCodeOfTheSameName()
    {
        foreach (var value in Enum.GetValues<ReauthenticationResultCode>())
        {
            Assert.Equal(value.ToString(), value.ToRevealAccountKeyResultCode().ToString());
        }
    }

    [Fact]
    public void ToModifyPasswordResultCode_MapsEveryValue_ToTheCodeOfTheSameName()
    {
        foreach (
            var value in Enum.GetValues<ReauthenticationResultCode>().Except(_identityOnlyCodes)
        )
        {
            Assert.Equal(value.ToString(), value.ToModifyPasswordResultCode().ToString());
        }
    }

    [Fact]
    public void ToDeregisterBasicAuthResultCode_MapsEveryValue()
    {
        Assert.Equal(
            DeregisterBasicAuthResultCode.NotFoundError,
            ReauthenticationResultCode.BasicAuthNotFoundError.ToDeregisterBasicAuthResultCode()
        );
        foreach (
            var value in Enum.GetValues<ReauthenticationResultCode>()
                .Except(_identityOnlyCodes)
                .Where(v => v != ReauthenticationResultCode.BasicAuthNotFoundError)
        )
        {
            Assert.Equal(value.ToString(), value.ToDeregisterBasicAuthResultCode().ToString());
        }
    }

    [Fact]
    public void ToRegisterPasswordResultCode_MapsTheTotpOutcomes()
    {
        Assert.Equal(
            RegisterPasswordResultCode.Success,
            ReauthenticationResultCode.Success.ToRegisterPasswordResultCode()
        );
        Assert.Equal(
            RegisterPasswordResultCode.SecondFactorRequiredError,
            ReauthenticationResultCode.SecondFactorRequiredError.ToRegisterPasswordResultCode()
        );
        Assert.Equal(
            RegisterPasswordResultCode.InvalidSecondFactorError,
            ReauthenticationResultCode.InvalidSecondFactorError.ToRegisterPasswordResultCode()
        );
    }

    [Fact]
    public void ToRegisterPasswordResultCode_Throws_ForAPasswordOutcome() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ReauthenticationResultCode.InvalidCurrentPasswordError.ToRegisterPasswordResultCode()
        );
}
