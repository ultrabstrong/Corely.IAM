using Corely.IAM.Web.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace Corely.IAM.Web.UnitTests.Security;

public class OAuthAuthorizeCookieTests
{
    private readonly MovableTimeProvider _time = new(
        new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc)
    );
    private readonly OAuthAuthorizeCookie _cookie;

    public OAuthAuthorizeCookieTests()
    {
        _cookie = new(new EphemeralDataProtectionProvider(), _time);
    }

    private OAuthAuthorizeState State() =>
        new(
            "app",
            "com.example.app:/callback",
            "st",
            "challenge",
            ["openid"],
            "n",
            false,
            _time.GetUtcNow().UtcDateTime
        );

    private static HttpContext WithCookieFrom(HttpContext written)
    {
        var setCookie = SetCookieHeaderValue.Parse(written.Response.Headers.SetCookie.ToString());
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = $"{setCookie.Name}={setCookie.Value}";
        return context;
    }

    [Fact]
    public void Set_ThenRead_RoundTrips()
    {
        var written = new DefaultHttpContext();
        _cookie.Set(written, State());

        Assert.Equivalent(State(), _cookie.Read(WithCookieFrom(written)), strict: true);
    }

    [Fact]
    public void Set_WritesAHostOnlySecureHttpOnlyCookie()
    {
        var written = new DefaultHttpContext();
        _cookie.Set(written, State());

        var setCookie = SetCookieHeaderValue.Parse(written.Response.Headers.SetCookie.ToString());
        Assert.Equal(OAuthAuthorizeCookie.NAME, setCookie.Name.ToString());
        Assert.True(setCookie.Secure);
        Assert.True(setCookie.HttpOnly);
        Assert.Equal("/", setCookie.Path.ToString());
        Assert.Equal(Microsoft.Net.Http.Headers.SameSiteMode.Lax, setCookie.SameSite);
    }

    [Fact]
    public void Read_IsNone_WithoutTheCookie() =>
        Assert.Null(_cookie.Read(new DefaultHttpContext()));

    [Fact]
    public void Read_IsNone_ForATamperedCookie()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = $"{OAuthAuthorizeCookie.NAME}=tampered";

        Assert.Null(_cookie.Read(context));
    }

    [Fact]
    public void Read_IsNone_OnceTheRequestIsTooOld()
    {
        var written = new DefaultHttpContext();
        _cookie.Set(written, State());
        _time.Advance(TimeSpan.FromSeconds(OAuthAuthorizeCookie.MAX_AGE_SECONDS));

        Assert.Null(_cookie.Read(WithCookieFrom(written)));
    }

    [Fact]
    public void Read_IsNone_ForACookieSealedForAnotherPurpose()
    {
        var protection = new EphemeralDataProtectionProvider();
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie =
            $"{OAuthAuthorizeCookie.NAME}={protection.CreateProtector("other").Protect("{}")}";

        Assert.Null(new OAuthAuthorizeCookie(protection, _time).Read(context));
    }

    private sealed class MovableTimeProvider(DateTime utcNow) : TimeProvider
    {
        private DateTimeOffset _now = new(utcNow);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now = _now.Add(by);
    }
}
