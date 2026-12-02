using System.Net;
using Corely.IAM.OAuthAuthorizationCodes.Entities;
using Microsoft.EntityFrameworkCore;

namespace Corely.IAM.Web.FunctionalTests.OAuth;

public class AuthorizeCrossSiteTests : OAuthTestBase
{
    private Task<int> CodeCountAsync() =>
        QueryAsync(db => db.Set<OAuthAuthorizationCodeEntity>().CountAsync());

    [Theory]
    [InlineData("cross-site")]
    [InlineData("same-site")]
    [InlineData(null)]
    public async Task AGetFromElsewhere_IssuesNoCode_EvenAfterAFreshSignIn(string? fetchSite)
    {
        using (await Client.GetAsync(AuthorizeUrl())) { }
        using (await SignInFromAuthorizeAsync()) { }

        using var response = await Client.GetAsync(AppRoutes.Authorize, fetchSite);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Contains("Continue to Test app?", html);
        Assert.Null(ReturnUriIn(html));
        Assert.Equal(0, await CodeCountAsync());
    }

    [Fact]
    public async Task AFreshAuthorizeRequest_FromAnotherApp_IssuesNoCode()
    {
        await SignInSuccessfullyAsync();

        using var response = await Client.GetAsync(AuthorizeUrl(), "cross-site");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, await CodeCountAsync());
    }

    [Fact]
    public async Task TheConfirmPost_NeedsAntiforgery()
    {
        await SignInSuccessfullyAsync();
        using (await Client.GetAsync(AuthorizeUrl())) { }

        using var response = await Client.PostFormWithoutAntiforgeryAsync(
            $"{AppRoutes.Authorize}?handler=Confirm",
            []
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await CodeCountAsync());
    }

    [Fact]
    public async Task TheSignInAgainPost_NeedsAntiforgery()
    {
        await SignInSuccessfullyAsync();

        using var response = await Client.PostFormWithoutAntiforgeryAsync(
            $"{AppRoutes.Authorize}?handler=SignInAgain",
            []
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(HasAuthCookies);
    }
}
