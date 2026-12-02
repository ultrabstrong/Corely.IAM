using Corely.IAM.Web.Configuration;
using Corely.IAM.Web.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;

namespace Corely.IAM.Web.UnitTests.Security;

public class OAuthAuthorizeRequestTests
{
    private const string REDIRECT_URI = "com.example.app:/callback";
    private const string CHALLENGE = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";
    private const string ISSUER = "https://auth.example.com";

    private static readonly OAuthNativeClient _client = new("app", "Acme", [REDIRECT_URI]);

    private static OAuthAuthorizeRequest Valid() =>
        new("code", "app", REDIRECT_URI, "st", CHALLENGE, "S256", "openid email", "n", null);

    [Fact]
    public void Failure_IsNone_ForAValidRequest() => Assert.Null(Valid().Failure(_client));

    [Fact]
    public void Failure_RefusesAnUnknownClient_WithoutRedirecting()
    {
        var failure = Valid().Failure(null);

        Assert.NotNull(failure);
        Assert.False(failure.MayRedirect);
    }

    [Fact]
    public void Failure_RefusesAnUnregisteredRedirect_WithoutRedirecting()
    {
        var failure = (Valid() with { RedirectUri = "com.evil.app:/callback" }).Failure(_client);

        Assert.NotNull(failure);
        Assert.False(failure.MayRedirect);
    }

    [Fact]
    public void Failure_RefusesAnOverlongState_WithoutRedirecting()
    {
        var failure = (
            Valid() with
            {
                State = new string('s', OAuthAuthorizeRequest.STATE_MAX_LENGTH + 1),
            }
        ).Failure(_client);

        Assert.False(failure!.MayRedirect);
    }

    public static TheoryData<string, string> RedirectedFailures() =>
        new()
        {
            { "response_type=token", OAuthAuthorizeFailure.UNSUPPORTED_RESPONSE_TYPE },
            { "code_challenge=", OAuthAuthorizeFailure.INVALID_REQUEST },
            { "code_challenge_method=plain", OAuthAuthorizeFailure.INVALID_REQUEST },
            { "code_challenge=short", OAuthAuthorizeFailure.INVALID_REQUEST },
            { "scope=openid documents.read", OAuthAuthorizeFailure.INVALID_SCOPE },
            { "prompt=consent", OAuthAuthorizeFailure.INVALID_REQUEST },
            { "prompt=none login", OAuthAuthorizeFailure.INVALID_REQUEST },
            { "nonce=" + new string('n', 256), OAuthAuthorizeFailure.INVALID_REQUEST },
        };

    [Theory]
    [MemberData(nameof(RedirectedFailures))]
    public void Failure_RedirectsBackWithTheError(string change, string error)
    {
        var (name, value) = (change.Split('=', 2)[0], change.Split('=', 2)[1]);
        var request = name switch
        {
            "response_type" => Valid() with { ResponseType = value },
            "code_challenge" => Valid() with { CodeChallenge = value },
            "code_challenge_method" => Valid() with { CodeChallengeMethod = value },
            "scope" => Valid() with { Scope = value },
            "prompt" => Valid() with { Prompt = value },
            _ => Valid() with { Nonce = value },
        };

        var failure = request.Failure(_client);

        Assert.NotNull(failure);
        Assert.True(failure.MayRedirect);
        Assert.Equal(error, failure.Error);
    }

    [Fact]
    public void Failure_AcceptsEverySupportedPromptAndNoScope()
    {
        foreach (var prompt in OAuthAuthorizeRequest.SupportedPrompts)
            Assert.Null((Valid() with { Prompt = prompt, Scope = null }).Failure(_client));
    }

    [Fact]
    public void ErrorRedirect_CarriesTheErrorStateAndIssuer()
    {
        var uri = Valid()
            .ErrorRedirect(
                new OAuthAuthorizeFailure(OAuthAuthorizeFailure.INVALID_SCOPE, "bad scope", true),
                ISSUER
            );

        var query = QueryHelpers.ParseQuery(uri[uri.IndexOf('?')..]);
        Assert.StartsWith(REDIRECT_URI + "?", uri);
        Assert.Equal(OAuthAuthorizeFailure.INVALID_SCOPE, query["error"]);
        Assert.Equal("bad scope", query["error_description"]);
        Assert.Equal("st", query["state"]);
        Assert.Equal(ISSUER, query["iss"]);
    }

    [Fact]
    public void FromQuery_ReadsEveryParameter_AndRefusesRepeats()
    {
        var request = OAuthAuthorizeRequest.FromQuery(
            new QueryCollection(
                QueryHelpers.ParseQuery(
                    $"?response_type=code&client_id=app&redirect_uri={Uri.EscapeDataString(REDIRECT_URI)}&state=st"
                        + $"&code_challenge={CHALLENGE}&code_challenge_method=S256&scope=openid&nonce=n&prompt=login&state=again"
                )
            )
        );

        Assert.Equal("code", request.ResponseType);
        Assert.Equal("app", request.ClientId);
        Assert.Equal(REDIRECT_URI, request.RedirectUri);
        Assert.Null(request.State);
        Assert.Equal(["login"], request.Prompts);
    }

    [Fact]
    public void ToState_SealsTheRequest_AndWhetherItNeedsAFreshSignIn()
    {
        var sealedUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var state = (Valid() with { Prompt = "login" }).ToState(sealedUtc);

        Assert.Equal("app", state.ClientId);
        Assert.Equal(REDIRECT_URI, state.RedirectUri);
        Assert.Equal("st", state.State);
        Assert.Equal(CHALLENGE, state.CodeChallenge);
        Assert.Equal(["openid", "email"], state.Scopes);
        Assert.Equal("n", state.Nonce);
        Assert.True(state.RequireFreshSignIn);
        Assert.Equal(sealedUtc, state.SealedUtc);
    }
}
