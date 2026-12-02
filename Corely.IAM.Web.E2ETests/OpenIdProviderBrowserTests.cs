using System.Text.Json;
using Corely.IAM.Web.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Corely.IAM.Web.E2ETests;

public class OpenIdProviderBrowserTests : IAsyncLifetime
{
    private const string CLIENT_PAGE = "/client-app/start";
    private const string CALLBACK = "/callback";

    private readonly BrowserAppFactory _app = new(openId: true);
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;
    private IPage _page = null!;

    public async ValueTask InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable(BrowserTestsFactAttribute.ENABLE_VARIABLE) != "1")
            return;

        await _app.StartAsync();
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new() { Headless = true });
        var context = await _browser.NewContextAsync(new() { BaseURL = _app.RootUri.ToString() });
        await ServeClientAppAsync(context);
        _page = await context.NewPageAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser != null)
            await _browser.DisposeAsync();
        _playwright?.Dispose();
        await _app.DisposeAsync();
    }

    private async Task ServeClientAppAsync(IBrowserContext context)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "ClientApp");
        var page = await File.ReadAllTextAsync(Path.Combine(folder, "client.html"));
        await context.RouteAsync(
            url => new Uri(url).AbsolutePath is CLIENT_PAGE or CALLBACK,
            route => route.FulfillAsync(new() { ContentType = "text/html", Body = page })
        );
        await context.RouteAsync(
            "**/client-app/*.js",
            async route =>
                await route.FulfillAsync(
                    new()
                    {
                        ContentType = "text/javascript",
                        Body = await File.ReadAllTextAsync(
                            Path.Combine(
                                folder,
                                Path.GetFileName(new Uri(route.Request.Url).AbsolutePath)
                            )
                        ),
                    }
                )
        );
    }

    [BrowserTestsFact]
    public async Task AnOffTheShelfClient_SignsInFromDiscovery_RenewsAndSignsOut()
    {
        await _page.GotoAsync(CLIENT_PAGE);

        await _page.WaitForURLAsync(url => url.Contains(AppRoutes.SignIn));
        await _page.FillAsync("input[name=Username]", BrowserAppFactory.USERNAME);
        await _page.FillAsync("input[name=Password]", BrowserAppFactory.PASSWORD);
        await _page.ClickAsync("form:has(input[name=Password]) button[type=submit]");

        await _page.WaitForURLAsync(url => url.Contains(CALLBACK));
        var result = _page.Locator("#result");
        await Assertions.Expect(result).Not.ToHaveTextAsync("working", new() { Timeout = 20000 });
        var text = await result.TextContentAsync();
        Assert.DoesNotContain("error", text);

        var json = JsonDocument.Parse(text!).RootElement;
        Assert.Equal(BrowserAppFactory.EMAIL, json.GetProperty("email").GetString());
        Assert.Equal(BrowserAppFactory.USERNAME, json.GetProperty("username").GetString());
        Assert.True(json.GetProperty("hasIdToken").GetBoolean());
        Assert.True(json.GetProperty("hasRefreshToken").GetBoolean());
        Assert.True(json.GetProperty("renewed").GetBoolean());
        Assert.Equal(200, json.GetProperty("signOut").GetInt32());
        Assert.Equal(401, json.GetProperty("userInfoAfterSignOut").GetInt32());
    }

    [BrowserTestsFact]
    public async Task TheReturnPage_HandsTheCodeBack_UnderTheHostsContentSecurityPolicy()
    {
        var cspViolations = new List<string>();
        _page.Console += (_, message) =>
        {
            if (message.Text.Contains("Content Security Policy"))
                cspViolations.Add(message.Text);
        };
        IResponse? returnPage = null;
        _page.Response += (_, response) =>
        {
            if (response.Url.Contains(AppRoutes.Authorize) && response.Status == 200)
                returnPage = response;
        };

        await _page.GotoAsync(CLIENT_PAGE);
        await _page.WaitForURLAsync(url => url.Contains(AppRoutes.SignIn));
        await _page.FillAsync("input[name=Username]", BrowserAppFactory.USERNAME);
        await _page.FillAsync("input[name=Password]", BrowserAppFactory.PASSWORD);
        await _page.ClickAsync("form:has(input[name=Password]) button[type=submit]");
        await _page.WaitForURLAsync(url => url.Contains(CALLBACK) && url.Contains("code="));

        Assert.NotNull(returnPage);
        Assert.Contains(
            "form-action 'self'",
            await returnPage.HeaderValueAsync("content-security-policy")
        );
        Assert.Empty(cspViolations);
    }
}
