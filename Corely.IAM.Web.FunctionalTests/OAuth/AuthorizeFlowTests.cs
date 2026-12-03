using System.Net;
using Corely.IAM.Web.Extensions;
using Corely.IAM.Web.Security;

namespace Corely.IAM.Web.FunctionalTests.OAuth;

public class AuthorizeFlowTests : OAuthTestBase
{
    private async Task<string> HtmlAsync(HttpResponseMessage response) =>
        await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    [Fact]
    public async Task SignedOut_SendsTheUserToSignIn_WithTheRequestSealedInACookie()
    {
        using var response = await Client.GetAsync(AuthorizeUrl());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(
            "/signin?returnUrl=%2Foauth%2Fauthorize",
            response.Headers.Location!.OriginalString
        );
        Assert.True(Client.Cookies.Contains(OAuthAuthorizeCookie.NAME));
        Assert.DoesNotContain(CHALLENGE, response.Headers.Location.OriginalString);
    }

    [Fact]
    public async Task AfterSigningIn_TheCodeGoesBackThroughThePage()
    {
        var code = await CodeThroughSignInAsync();

        Assert.False(string.IsNullOrWhiteSpace(code));
        Assert.False(Client.Cookies.Contains(OAuthAuthorizeCookie.NAME));
    }

    [Fact]
    public async Task TheReturnPage_CarriesStateAndIssuer_AndIsNeverCached()
    {
        using (await Client.GetAsync(AuthorizeUrl())) { }
        using (await SignInFromAuthorizeAsync()) { }

        using var back = await Client.GetAsync(AppRoutes.Authorize, "same-origin");
        var returnUri = ReturnUriIn(await HtmlAsync(back))!;

        Assert.Equal(HttpStatusCode.OK, back.StatusCode);
        Assert.Null(back.Headers.Location);
        Assert.StartsWith(REDIRECT_URI + "?", returnUri);
        Assert.Equal(STATE, QueryOf(returnUri)["state"]);
        Assert.Equal(ISSUER, QueryOf(returnUri)["iss"]);
        Assert.Contains("no-store", back.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task AnAlreadySignedInBrowser_IsAskedToConfirm_ThenGetsTheCode()
    {
        await SignInSuccessfullyAsync();
        Clock.AdvanceSeconds(5);

        using var start = await Client.GetAsync(AuthorizeUrl());
        var confirmPage = await HtmlAsync(start);
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        Assert.Contains("Continue to Test app?", confirmPage);
        Assert.Null(ReturnUriIn(confirmPage));

        using var confirmed = await Client.PostFormAsync(
            $"{AppRoutes.Authorize}?handler=Confirm",
            [],
            await Client.GetAntiforgeryTokenAsync(AppRoutes.Authorize)
        );

        Assert.NotNull(ReturnUriIn(await HtmlAsync(confirmed)));
    }

    [Fact]
    public async Task ANewUserWithNoAccount_SignsUpCreatesAnAccount_AndGetsBackToTheApp()
    {
        using (var start = await Client.GetAsync(AuthorizeUrl(prompt: "create")))
            Assert.Equal(
                AppRoutes.Register.WithReturnUrl(AppRoutes.Authorize),
                start.Headers.Location!.OriginalString
            );
        using (
            var registered = await Client.PostFormAsync(
                AppRoutes.Register,
                new Dictionary<string, string>
                {
                    ["Username"] = "new-app-user",
                    ["Email"] = "new-app-user@example.com",
                    ["Password"] = "New!Pass1234",
                    ["ConfirmPassword"] = "New!Pass1234",
                    ["ReturnUrl"] = AppRoutes.Authorize,
                }
            )
        )
            Assert.Equal(AppRoutes.Authorize, registered.Headers.Location!.OriginalString);

        using (var noAccount = await Client.GetAsync(AppRoutes.Authorize, "same-origin"))
            Assert.Equal(
                AppRoutes.SelectAccount.WithReturnUrl(AppRoutes.Authorize),
                noAccount.Headers.Location!.OriginalString
            );
        using (
            var selectAccount = await Client.GetAsync(
                AppRoutes.SelectAccount.WithReturnUrl(AppRoutes.Authorize)
            )
        )
            Assert.Contains(
                WebUtility.HtmlEncode(AppRoutes.CreateAccount.WithReturnUrl(AppRoutes.Authorize)),
                await HtmlAsync(selectAccount)
            );
        using (
            var created = await Client.PostFormAsync(
                AppRoutes.CreateAccount,
                new Dictionary<string, string>
                {
                    ["AccountName"] = "New App Account",
                    ["ReturnUrl"] = AppRoutes.Authorize,
                }
            )
        )
            Assert.Equal(AppRoutes.Authorize, created.Headers.Location!.OriginalString);

        using var back = await Client.GetAsync(AppRoutes.Authorize, "same-origin");

        Assert.NotNull(ReturnUriIn(await HtmlAsync(back)));
    }

    [Fact]
    public async Task AnUnknownClient_IsRefusedOnThePage_WithoutRedirecting()
    {
        using var response = await Client.GetAsync(AuthorizeUrl(clientId: "not-registered"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task AnUnregisteredRedirect_IsRefusedOnThePage_WithoutRedirecting()
    {
        using var response = await Client.GetAsync(
            AuthorizeUrl(redirectUri: "https://evil.example.com/cb")
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task AnUnknownScope_RedirectsBackWithTheError()
    {
        using var response = await Client.GetAsync(AuthorizeUrl(scope: "openid documents.read"));

        var location = response.Headers.Location!.OriginalString;
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith(REDIRECT_URI, location);
        Assert.Equal(OAuthAuthorizeFailure.INVALID_SCOPE, QueryOf(location)["error"]);
        Assert.Equal(STATE, QueryOf(location)["state"]);
    }

    [Fact]
    public async Task PromptNone_ReportsLoginRequired_WhenSignedOut()
    {
        using var response = await Client.GetAsync(AuthorizeUrl(prompt: "none"));

        Assert.Equal(
            OAuthAuthorizeFailure.LOGIN_REQUIRED,
            QueryOf(response.Headers.Location!.OriginalString)["error"]
        );
    }

    [Fact]
    public async Task PromptNone_ReportsInteractionRequired_WhenSignedIn()
    {
        await SignInSuccessfullyAsync();

        using var response = await Client.GetAsync(AuthorizeUrl(prompt: "none"));

        Assert.Equal(
            OAuthAuthorizeFailure.INTERACTION_REQUIRED,
            QueryOf(response.Headers.Location!.OriginalString)["error"]
        );
    }

    [Fact]
    public async Task PromptCreate_OpensSignUp()
    {
        using var response = await Client.GetAsync(AuthorizeUrl(prompt: "create"));

        Assert.Equal(
            "/register?returnUrl=%2Foauth%2Fauthorize",
            response.Headers.Location!.OriginalString
        );
    }

    [Fact]
    public async Task PromptSelectAccount_GoesThroughAccountSelection()
    {
        await SignInSuccessfullyAsync();

        using var response = await Client.GetAsync(AuthorizeUrl(prompt: "select_account"));

        Assert.Equal(
            "/select-account?returnUrl=%2Foauth%2Fauthorize",
            response.Headers.Location!.OriginalString
        );
    }

    [Fact]
    public async Task PromptLogin_AsksASignedInBrowserToSignInAgain_AndSignsOutOnlyOnThePost()
    {
        await SignInSuccessfullyAsync();

        using var start = await Client.GetAsync(AuthorizeUrl(prompt: "login"));
        Assert.Contains("Sign in again", await HtmlAsync(start));
        Assert.True(HasAuthCookies);

        using var posted = await Client.PostFormAsync(
            $"{AppRoutes.Authorize}?handler=SignInAgain",
            [],
            await Client.GetAntiforgeryTokenAsync(AppRoutes.Authorize)
        );

        Assert.Equal(
            "/signin?returnUrl=%2Foauth%2Fauthorize",
            posted.Headers.Location!.OriginalString
        );
        Assert.False(HasAuthCookies);
    }

    [Fact]
    public async Task ContinuingWithoutTheSealedRequest_ShowsThatItExpired()
    {
        await SignInSuccessfullyAsync();

        using var response = await Client.GetAsync(AppRoutes.Authorize, "same-origin");

        Assert.Contains("This sign in has expired", await HtmlAsync(response));
    }

    [Fact]
    public async Task TheSealedRequest_ExpiresAfterTenMinutes()
    {
        using (await Client.GetAsync(AuthorizeUrl())) { }
        Clock.AdvanceSeconds(OAuthAuthorizeCookie.MAX_AGE_SECONDS);
        using (await SignInFromAuthorizeAsync()) { }

        using var back = await Client.GetAsync(AppRoutes.Authorize, "same-origin");

        Assert.Contains("This sign in has expired", await HtmlAsync(back));
    }

    [Fact]
    public async Task TheReturnScript_IsServed()
    {
        using var response = await Client.GetAsync("/_content/Corely.IAM.Web/js/oauth-return.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
