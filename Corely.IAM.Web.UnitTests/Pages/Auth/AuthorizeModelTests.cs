using Corely.IAM.Services;
using Corely.IAM.Users.Providers;
using Corely.IAM.Web.Configuration;
using Corely.IAM.Web.Pages.Authentication;
using Corely.IAM.Web.Security;
using Corely.IAM.Web.UnitTests.Helpers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Corely.IAM.Web.UnitTests.Pages.Auth;

public class AuthorizeModelTests
{
    [Fact]
    public void EveryHandler_RefusesFraming_AndCaching_WithoutRelyingOnTheHost()
    {
        var model = new AuthorizeModel(
            Mock.Of<IOpenIdProviderService>(),
            Mock.Of<IAuthenticationService>(),
            Mock.Of<IUserContextProvider>(),
            Mock.Of<IAuthCookieManager>(),
            Options.Create(new IAMWebOptions()),
            TimeProvider.System
        )
        {
            PageContext = PageTestHelpers.CreatePageContext(),
        };
        model.HttpContext.Response.Headers.ContentSecurityPolicy = "default-src 'self'";

        model.OnPageHandlerExecuting(
            new PageHandlerExecutingContext(
                model.PageContext,
                [],
                null,
                new Dictionary<string, object?>(),
                model
            )
        );

        var headers = model.HttpContext.Response.Headers;
        Assert.Equal("DENY", headers.XFrameOptions);
        Assert.Equal(
            ["default-src 'self'", "frame-ancestors 'none'"],
            headers.ContentSecurityPolicy.Select(v => v!)
        );
        Assert.Equal("no-store", headers.CacheControl);
    }
}
