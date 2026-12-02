using System.Security.Cryptography;
using System.Text.Json;
using Corely.Common.Extensions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;

namespace Corely.IAM.Web.Security;

internal sealed class OAuthAuthorizeCookie(
    IDataProtectionProvider dataProtectionProvider,
    TimeProvider timeProvider
)
{
    public const string NAME = "__Host-oauth_authorize";
    public const string PROTECTION_PURPOSE = "Corely.IAM.Web.OAuthAuthorize";
    public const int MAX_AGE_SECONDS = 600;

    private readonly IDataProtector _protector = dataProtectionProvider
        .ThrowIfNull(nameof(dataProtectionProvider))
        .CreateProtector(PROTECTION_PURPOSE);
    private readonly TimeProvider _timeProvider = timeProvider.ThrowIfNull(nameof(timeProvider));

    public void Set(HttpContext context, OAuthAuthorizeState state) =>
        context.Response.Cookies.Append(
            NAME,
            _protector.Protect(JsonSerializer.Serialize(state)),
            Options(_timeProvider.GetUtcNow().AddSeconds(MAX_AGE_SECONDS))
        );

    public OAuthAuthorizeState? Read(HttpContext context)
    {
        var value = context.Request.Cookies[NAME];
        if (value is null)
            return null;

        try
        {
            var state = JsonSerializer.Deserialize<OAuthAuthorizeState>(
                _protector.Unprotect(value)
            );
            return
                state is not null
                && state.SealedUtc.AddSeconds(MAX_AGE_SECONDS)
                    > _timeProvider.GetUtcNow().UtcDateTime
                ? state
                : null;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            return null;
        }
    }

    public void Delete(HttpContext context) => context.Response.Cookies.Delete(NAME, Options(null));

    private static CookieOptions Options(DateTimeOffset? expires) =>
        new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = expires,
        };
}
