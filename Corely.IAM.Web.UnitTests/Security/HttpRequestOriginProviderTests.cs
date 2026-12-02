using System.Net;
using Corely.IAM.Web.Security;
using Microsoft.AspNetCore.Http;

namespace Corely.IAM.Web.UnitTests.Security;

public class HttpRequestOriginProviderTests
{
    [Fact]
    public void GetRequestOrigin_ReadsTheAddressAndTheUserAgent()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");
        context.Request.Headers.UserAgent =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:133.0) Gecko/20100101 Firefox/133.0";

        var origin = new HttpRequestOriginProvider(
            new HttpContextAccessor { HttpContext = context }
        ).GetRequestOrigin();

        Assert.Equal("203.0.113.7", origin.IpAddress);
        Assert.Equal("Firefox", origin.Device!.Browser);
    }

    [Fact]
    public void GetRequestOrigin_IsNone_OutsideARequest()
    {
        var origin = new HttpRequestOriginProvider(new HttpContextAccessor()).GetRequestOrigin();

        Assert.Null(origin.IpAddress);
        Assert.Null(origin.Device);
    }

    [Fact]
    public void GetRequestOrigin_HasNoAddress_WhenTheConnectionHasNone()
    {
        var origin = new HttpRequestOriginProvider(
            new HttpContextAccessor { HttpContext = new DefaultHttpContext() }
        ).GetRequestOrigin();

        Assert.Null(origin.IpAddress);
    }
}
