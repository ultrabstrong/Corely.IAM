using Corely.IAM.Web.Configuration;
using Corely.IAM.Web.Extensions;
using Microsoft.AspNetCore.Builder;

namespace Corely.IAM.Web.FunctionalTests.OAuth;

public class OpenIdEndpointMappingTests
{
    private static Action Map(Action<IAMWebOptions> configure) =>
        () =>
        {
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddIAMWeb(configure);
            using var app = builder.Build();
            app.MapIAMOpenIdEndpoints();
        };

    private static void Valid(IAMWebOptions options)
    {
        options.AcceptBearerTokens = true;
        options.OpenIdIssuer = "https://auth.example.com";
        options.OAuthNativeClients.Add(new("app", "App", ["com.example.app:/cb"]));
    }

    [Fact]
    public void Maps_AValidSetup() => Map(Valid)();

    [Fact]
    public void RefusesToMap_WithoutBearerTokens() =>
        Assert.Contains(
            nameof(IAMWebOptions.AcceptBearerTokens),
            Assert
                .Throws<InvalidOperationException>(
                    Map(o =>
                    {
                        Valid(o);
                        o.AcceptBearerTokens = false;
                    })
                )
                .Message
        );

    [Theory]
    [InlineData(null)]
    [InlineData("auth.example.com")]
    [InlineData("http://auth.example.com")]
    [InlineData("https://auth.example.com/")]
    [InlineData("https://auth.example.com/path")]
    [InlineData("https://auth.example.com?x=1")]
    public void RefusesToMap_WithoutAnIssuerOrigin(string? issuer) =>
        Assert.Contains(
            nameof(IAMWebOptions.OpenIdIssuer),
            Assert
                .Throws<InvalidOperationException>(
                    Map(o =>
                    {
                        Valid(o);
                        o.OpenIdIssuer = issuer;
                    })
                )
                .Message
        );

    [Fact]
    public void Maps_ALoopbackIssuerOverHttp_ForLocalDevelopment() =>
        Map(o =>
        {
            Valid(o);
            o.OpenIdIssuer = "http://127.0.0.1:5000";
        })();

    [Fact]
    public void RefusesToMap_ABadClientRegistration() =>
        Assert.Contains(
            "localhost",
            Assert
                .Throws<InvalidOperationException>(
                    Map(o =>
                    {
                        Valid(o);
                        o.OAuthNativeClients.Add(new("other", "Other", ["http://localhost/cb"]));
                    })
                )
                .Message
        );

    [Fact]
    public void RefusesToMap_AClientIdRegisteredTwice() =>
        Assert.Contains(
            "more than once",
            Assert
                .Throws<InvalidOperationException>(
                    Map(o =>
                    {
                        Valid(o);
                        o.OAuthNativeClients.Add(new("app", "Again", ["com.example.app:/cb"]));
                    })
                )
                .Message
        );
}
