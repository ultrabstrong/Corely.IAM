using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.OAuthAuthorizationCodes.Validators;

namespace Corely.IAM.UnitTests.OAuthAuthorizationCodes.Validators;

public class IssueOAuthAuthorizationCodeRequestValidatorTests
{
    private const string CHALLENGE = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";

    private readonly IssueOAuthAuthorizationCodeRequestValidator _validator = new();

    private static IssueOAuthAuthorizationCodeRequest Valid() =>
        new(
            "app",
            "com.example.app:/callback",
            CHALLENGE,
            [
                IssueOAuthAuthorizationCodeRequest.OPENID_SCOPE,
                IssueOAuthAuthorizationCodeRequest.EMAIL_SCOPE,
            ],
            "nonce"
        );

    [Fact]
    public void AcceptsAValidRequest() => Assert.True(_validator.Validate(Valid()).IsValid);

    [Fact]
    public void AcceptsNoScopesAndNoNonce() =>
        Assert.True(_validator.Validate(Valid() with { Scopes = [], Nonce = null }).IsValid);

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void RefusesAnEmptyClientId(string clientId) =>
        Assert.False(_validator.Validate(Valid() with { OAuthClientId = clientId }).IsValid);

    [Fact]
    public void RefusesAClientIdOverTheLimit() =>
        Assert.False(
            _validator
                .Validate(
                    Valid() with
                    {
                        OAuthClientId = new string(
                            'c',
                            IssueOAuthAuthorizationCodeRequest.CLIENT_ID_MAX_LENGTH + 1
                        ),
                    }
                )
                .IsValid
        );

    [Fact]
    public void RefusesARedirectUriOverTheLimit() =>
        Assert.False(
            _validator
                .Validate(
                    Valid() with
                    {
                        RedirectUri =
                            "https://a/"
                            + new string(
                                'r',
                                IssueOAuthAuthorizationCodeRequest.REDIRECT_URI_MAX_LENGTH
                            ),
                    }
                )
                .IsValid
        );

    [Theory]
    [InlineData("short")]
    [InlineData("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cMX")]
    [InlineData("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw+cM")]
    public void RefusesAChallengeThatIsNotABase64UrlSha256(string challenge) =>
        Assert.False(_validator.Validate(Valid() with { CodeChallenge = challenge }).IsValid);

    [Fact]
    public void RefusesAnUnknownScope() =>
        Assert.False(_validator.Validate(Valid() with { Scopes = ["documents.read"] }).IsValid);

    [Fact]
    public void RefusesANonceOverTheLimit() =>
        Assert.False(
            _validator
                .Validate(
                    Valid() with
                    {
                        Nonce = new string(
                            'n',
                            IssueOAuthAuthorizationCodeRequest.NONCE_MAX_LENGTH + 1
                        ),
                    }
                )
                .IsValid
        );
}
