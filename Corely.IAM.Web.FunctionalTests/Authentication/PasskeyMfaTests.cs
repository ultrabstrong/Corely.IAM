using System.Net;
using System.Text.Json;
using Corely.IAM.Models;
using Corely.IAM.Services;
using Corely.IAM.UnitTests;
using Corely.IAM.Web.FunctionalTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Corely.IAM.Web.FunctionalTests.Authentication;

public class PasskeyMfaTests : FunctionalTestBase, IDisposable
{
    private readonly FakeAuthenticator _authenticator = FakeAuthenticator.Es256();

    protected override IReadOnlyDictionary<string, string> Settings =>
        new Dictionary<string, string>
        {
            ["SecurityOptions:PasskeyRelyingPartyId"] = FakeAuthenticator.RP_ID,
            ["SecurityOptions:PasskeyRelyingPartyName"] = "Example",
        };

    public void Dispose() => _authenticator.Dispose();

    private Task RegisterPasskeyAsync() =>
        Factory.WithScopeAsync(async services =>
        {
            var signIn = await services
                .GetRequiredService<IAuthenticationService>()
                .SignInAsync(
                    new SignInRequest(SeedData.OwnerUsername, SeedData.OwnerPassword, "seed-device")
                );
            Assert.Equal(SignInResultCode.Success, signIn.ResultCode);
            var registration = services.GetRequiredService<IRegistrationService>();
            var start = await registration.StartPasskeyRegistrationAsync(
                new StartPasskeyRegistrationRequest()
            );
            var result = await registration.RegisterPasskeyAsync(
                new RegisterPasskeyRequest(
                    Name: "Laptop",
                    Attestation: _authenticator.Attest(
                        FakeAuthenticator.ChallengeOf(start.OptionsJson!)
                    )
                )
            );
            Assert.Equal(RegisterPasskeyResultCode.Success, result.ResultCode);
        });

    private async Task<(
        string ChallengeToken,
        string? Antiforgery,
        string Html
    )> OpenChallengeAsync()
    {
        using (var signIn = await SignInAsync())
            Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);

        using var page = await Client.GetAsync(AppRoutes.VerifyMfa);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return (
            Html.InputValue(html, "MfaChallengeToken")!,
            Html.InputValue(html, "__RequestVerificationToken"),
            html
        );
    }

    private Task<HttpResponseMessage> RequestOptionsAsync(
        string challengeToken,
        string? antiforgery
    ) =>
        Client.PostFormAsync(
            $"{AppRoutes.VerifyMfa}?handler=PasskeyOptions",
            new Dictionary<string, string> { ["MfaChallengeToken"] = challengeToken },
            antiforgery
        );

    [Fact]
    public async Task VerifyMfa_OffersThePasskey_FirstWhenItIsTheOnlyFactor()
    {
        await RegisterPasskeyAsync();

        var (_, _, html) = await OpenChallengeAsync();

        Assert.Contains("data-passkey-mfa", html);
        Assert.Contains("btn btn-primary w-100\" data-passkey-button", html);
    }

    [Fact]
    public async Task VerifyMfa_WithAPasskey_CompletesSignIn()
    {
        await RegisterPasskeyAsync();
        var (challengeToken, antiforgery, _) = await OpenChallengeAsync();

        using var options = await RequestOptionsAsync(challengeToken, antiforgery);
        Assert.Equal(HttpStatusCode.OK, options.StatusCode);
        Assert.Equal("application/json", options.Content.Headers.ContentType!.MediaType);
        var json = await options.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        _authenticator.SignCount = 1;
        var assertion = _authenticator.Assert(FakeAuthenticator.ChallengeOf(json));

        using var response = await Client.PostFormAsync(
            AppRoutes.VerifyMfa,
            new Dictionary<string, string>
            {
                ["MfaChallengeToken"] = challengeToken,
                ["PasskeyAssertionJson"] = JsonSerializer.Serialize(
                    assertion,
                    JsonSerializerOptions.Web
                ),
            },
            antiforgery
        );

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(HasAuthCookies);
    }

    [Fact]
    public async Task VerifyMfa_WithAPasskeyForAnotherChallenge_DoesNotSignIn()
    {
        await RegisterPasskeyAsync();
        var (challengeToken, antiforgery, _) = await OpenChallengeAsync();

        using var response = await Client.PostFormAsync(
            AppRoutes.VerifyMfa,
            new Dictionary<string, string>
            {
                ["MfaChallengeToken"] = challengeToken,
                ["PasskeyAssertionJson"] = JsonSerializer.Serialize(
                    _authenticator.Assert("not-the-challenge"),
                    JsonSerializerOptions.Web
                ),
            },
            antiforgery
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(HasAuthCookies);
    }

    [Fact]
    public async Task PasskeyOptions_RefuseAnUnknownChallengeToken()
    {
        await RegisterPasskeyAsync();
        var (_, antiforgery, _) = await OpenChallengeAsync();

        using var response = await RequestOptionsAsync("unknown", antiforgery);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PasskeyOptions_RefuseARequestWithoutTheAntiforgeryToken()
    {
        await RegisterPasskeyAsync();
        var (challengeToken, _, _) = await OpenChallengeAsync();

        using var response = await RequestOptionsAsync(challengeToken, null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task VerifyMfa_WithOnlyTotp_OffersNoPasskey()
    {
        var html = await GetVerifyMfaPageAsync();

        Assert.DoesNotContain("data-passkey-mfa", html);
    }
}
