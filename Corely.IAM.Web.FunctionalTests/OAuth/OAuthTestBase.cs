using System.Net;
using System.Text.RegularExpressions;
using Corely.IAM.Web.FunctionalTests.Infrastructure;
using Corely.IAM.WebApp;
using Microsoft.AspNetCore.WebUtilities;

namespace Corely.IAM.Web.FunctionalTests.OAuth;

public abstract partial class OAuthTestBase : FunctionalTestBase
{
    protected const string ISSUER = "https://localhost";
    protected const string CLIENT_ID = WebAppOpenId.TEST_CLIENT_ID;
    protected const string REDIRECT_URI = "http://127.0.0.1:5555/callback";
    protected const string VERIFIER = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
    protected const string CHALLENGE = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";
    protected const string STATE = "state-123";

    protected override IReadOnlyDictionary<string, string> Settings =>
        new Dictionary<string, string> { [WebAppOpenId.ISSUER_KEY] = ISSUER };

    protected static string AuthorizeUrl(
        string scope = "openid profile email",
        string? prompt = null,
        string clientId = CLIENT_ID,
        string redirectUri = REDIRECT_URI
    ) =>
        QueryHelpers.AddQueryString(
            AppRoutes.Authorize,
            new Dictionary<string, string?>
            {
                ["response_type"] = "code",
                ["client_id"] = clientId,
                ["redirect_uri"] = redirectUri,
                ["state"] = STATE,
                ["code_challenge"] = CHALLENGE,
                ["code_challenge_method"] = "S256",
                ["scope"] = scope,
                ["nonce"] = "nonce-1",
                ["prompt"] = prompt,
            }.Where(p => p.Value is not null)
        );

    protected static string? ReturnUriIn(string html)
    {
        var match = ReturnLinkRegex().Match(html);
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : null;
    }

    protected static IDictionary<string, string> QueryOf(string uri) =>
        QueryHelpers
            .ParseQuery(uri[uri.IndexOf('?')..])
            .ToDictionary(p => p.Key, p => p.Value.ToString());

    protected Task<HttpResponseMessage> SignInFromAuthorizeAsync() =>
        Client.PostFormAsync(
            AppRoutes.SignIn,
            new Dictionary<string, string>
            {
                ["Username"] = SeedData.OwnerUsername,
                ["Password"] = SeedData.OwnerPassword,
                ["ReturnUrl"] = AppRoutes.Authorize,
            }
        );

    protected async Task<string> CodeThroughSignInAsync(string scope = "openid profile email")
    {
        using (var start = await Client.GetAsync(AuthorizeUrl(scope)))
            Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        using (var signIn = await SignInFromAuthorizeAsync())
            Assert.Equal(AppRoutes.Authorize, signIn.Headers.Location!.OriginalString);

        using var back = await Client.GetAsync(AppRoutes.Authorize, "same-origin");
        var html = await back.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var returnUri = ReturnUriIn(html);
        Assert.NotNull(returnUri);
        return QueryOf(returnUri)["code"];
    }

    protected Task<HttpResponseMessage> PostTokenAsync(Dictionary<string, string> form) =>
        Client.PostFormWithoutAntiforgeryAsync("/oauth/token", form);

    protected Task<HttpResponseMessage> RedeemAsync(string code, string verifier = VERIFIER) =>
        PostTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = REDIRECT_URI,
                ["client_id"] = CLIENT_ID,
                ["code_verifier"] = verifier,
            }
        );

    [GeneratedRegex("""href="([^"]+)"[^>]*data-oauth-return""")]
    private static partial Regex ReturnLinkRegex();
}
