using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.OAuthAuthorizationCodes.Validators;

namespace Corely.IAM.UnitTests.OAuthAuthorizationCodes.Validators;

public class RedeemOAuthAuthorizationCodeRequestValidatorTests
{
    private readonly RedeemOAuthAuthorizationCodeRequestValidator _validator = new();

    private static RedeemOAuthAuthorizationCodeRequest Valid(string? deviceId = null) =>
        new("code", "app", "com.example.app:/callback", "verifier", "https://i", deviceId);

    [Fact]
    public void AcceptsNoDeviceId() => Assert.True(_validator.Validate(Valid()).IsValid);

    [Fact]
    public void AcceptsEveryUnreservedCharacter_AtTheLimit() =>
        Assert.True(
            _validator
                .Validate(
                    Valid(
                        "Az09-._~".PadRight(
                            RedeemOAuthAuthorizationCodeRequest.DEVICE_ID_MAX_LENGTH,
                            'x'
                        )
                    )
                )
                .IsValid
        );

    [Fact]
    public void RefusesADeviceIdOverTheLimit() =>
        Assert.False(
            _validator
                .Validate(
                    Valid(
                        new string(
                            'a',
                            RedeemOAuthAuthorizationCodeRequest.DEVICE_ID_MAX_LENGTH + 1
                        )
                    )
                )
                .IsValid
        );

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("phone 1")]
    [InlineData("phone:1")]
    [InlineData("phone,1")]
    [InlineData("phone/1")]
    [InlineData("téléphone")]
    public void RefusesADeviceIdOutsideTheUnreservedCharacters(string deviceId) =>
        Assert.False(_validator.Validate(Valid(deviceId)).IsValid);
}
