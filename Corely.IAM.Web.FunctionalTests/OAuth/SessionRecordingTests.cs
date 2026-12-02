using System.Net;
using System.Text.Json;
using Corely.IAM.Security.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Corely.IAM.Web.FunctionalTests.OAuth;

public class SessionRecordingTests : OAuthTestBase
{
    private const string BROWSER =
        "Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1";
    private const string APP_HTTP_LIBRARY = "okhttp/4.12.0";

    protected override void ConfigureTestServices(IServiceCollection services) =>
        services.AddSingleton<IStartupFilter, FixedRemoteAddress>();

    private async Task<HttpResponseMessage> WithUserAgent(
        string userAgent,
        Func<Task<HttpResponseMessage>> send
    )
    {
        Client.DefaultUserAgent = userAgent;
        try
        {
            return await send();
        }
        finally
        {
            Client.DefaultUserAgent = null;
        }
    }

    [Fact]
    public async Task ASignIn_RecordsTheBrowsersDeviceAndAddress()
    {
        using (await WithUserAgent(BROWSER, () => SignInFromAuthorizeAsync())) { }

        var row = await CurrentAuthTokenRowAsync();

        var device = SessionDevice.FromStoredValue(row.Device)!;
        Assert.Equal("Safari", device.Browser);
        Assert.Equal("iOS", device.OperatingSystem);
        Assert.Equal(FixedRemoteAddress.ADDRESS, row.IpAddress);
    }

    [Fact]
    public async Task AnAppSession_DescribesThePhone_NotTheAppsHttpLibrary()
    {
        string code;
        using (await WithUserAgent(BROWSER, () => Client.GetAsync(AuthorizeUrl()))) { }
        using (await WithUserAgent(BROWSER, () => SignInFromAuthorizeAsync())) { }
        using (
            var back = await WithUserAgent(
                BROWSER,
                () => Client.GetAsync(AppRoutes.Authorize, "same-origin")
            )
        )
            code = QueryOf(
                ReturnUriIn(
                    await back.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)
                )!
            )["code"];

        using var redeemed = await WithUserAgent(APP_HTTP_LIBRARY, () => RedeemAsync(code));
        Assert.Equal(HttpStatusCode.OK, redeemed.StatusCode);

        var appSession = await QueryAsync(db =>
            db.AuthTokens.AsNoTracking().SingleAsync(t => t.OAuthClientId == CLIENT_ID)
        );
        Assert.Equal("Safari", SessionDevice.FromStoredValue(appSession.Device)!.Browser);
        Assert.Equal(FixedRemoteAddress.ADDRESS, appSession.IpAddress);
    }

    private sealed class FixedRemoteAddress : IStartupFilter
    {
        public const string ADDRESS = "203.0.113.7";

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
            app =>
            {
                app.Use(
                    (context, nextMiddleware) =>
                    {
                        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse(ADDRESS);
                        return nextMiddleware(context);
                    }
                );
                next(app);
            };
    }
}
