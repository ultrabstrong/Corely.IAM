using Corely.IAM.Web.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Corely.IAM.Web.E2ETests;

public class PasskeyBrowserTests : IAsyncLifetime
{
    private readonly BrowserAppFactory _app = new();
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
        var context = await _browser.NewContextAsync(
            new() { BaseURL = _app.RootUri.ToString(), IgnoreHTTPSErrors = true }
        );
        _page = await context.NewPageAsync();
        var cdp = await context.NewCDPSessionAsync(_page);
        await cdp.SendAsync("WebAuthn.enable");
        await cdp.SendAsync(
            "WebAuthn.addVirtualAuthenticator",
            new Dictionary<string, object>
            {
                ["options"] = new Dictionary<string, object>
                {
                    ["protocol"] = "ctap2",
                    ["transport"] = "internal",
                    ["hasResidentKey"] = true,
                    ["hasUserVerification"] = true,
                    ["isUserVerified"] = true,
                    ["automaticPresenceSimulation"] = true,
                },
            }
        );
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser != null)
            await _browser.DisposeAsync();
        _playwright?.Dispose();
        await _app.DisposeAsync();
    }

    private async Task SignInWithPasswordAsync()
    {
        await _page.GotoAsync(AppRoutes.SignIn);
        await _page.FillAsync("input[name=Username]", BrowserAppFactory.USERNAME);
        await _page.FillAsync("input[name=Password]", BrowserAppFactory.PASSWORD);
        await _page.ClickAsync("form:has(input[name=Password]) button[type=submit]");
    }

    private Task ExpectTextAsync(string text) =>
        Assertions.Expect(_page.GetByText(text).First).ToBeVisibleAsync(new() { Timeout = 15000 });

    private async Task ClickOnceInteractiveAsync(string selector, string shownAfter)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            if (await _page.GetByText(shownAfter).First.IsVisibleAsync())
                return;

            try
            {
                await _page.ClickAsync(selector, new() { Timeout = 1000 });
                await Assertions
                    .Expect(_page.GetByText(shownAfter).First)
                    .ToBeVisibleAsync(new() { Timeout = 2000 });
                return;
            }
            catch (PlaywrightException) { }
            catch (TimeoutException) { }
        }
        await ExpectTextAsync(shownAfter);
    }

    [BrowserTestsFact]
    public async Task APasskey_IsAddedOnTheProfile_UsedToSignIn_AndRemovedWithItself()
    {
        await SignInWithPasswordAsync();
        await _page.WaitForURLAsync(url => !url.Contains(AppRoutes.SignIn));

        await _page.GotoAsync(WebApp.WebAppRoutes.Profile);
        await ClickOnceInteractiveAsync("text=Add a Passkey", "Save your recovery codes");
        await _page.ClickAsync("text=I've saved my recovery codes");
        await ExpectTextAsync("Passkey added. Rename it from its row.");
        await Assertions.Expect(_page.Locator(".modal")).ToHaveCountAsync(0);
        Assert.Equal(1, await _app.PasskeyCountAsync());

        await _page.GotoAsync(AppRoutes.SignOut);
        await _page.ClickAsync("form button[type=submit]");
        await _page.WaitForURLAsync(url => url.Contains(AppRoutes.SignIn));
        await SignInWithPasswordAsync();
        await _page.WaitForURLAsync(url => url.Contains(AppRoutes.VerifyMfa));
        await _page.ClickAsync("[data-passkey-button]");
        await _page.WaitForURLAsync(url => !url.Contains(AppRoutes.VerifyMfa));

        await _page.GotoAsync(WebApp.WebAppRoutes.Profile);
        await ExpectTextAsync("Passkey 1");
        await ClickOnceInteractiveAsync(
            "button[title=Remove]",
            "You can no longer sign in with it."
        );
        await _page.Locator(".modal").GetByText("Use a passkey").ClickAsync();
        await ExpectTextAsync("Passkey removed.");
        await Assertions.Expect(_page.Locator(".modal")).ToHaveCountAsync(0);
        Assert.Equal(0, await _app.PasskeyCountAsync());
    }
}
