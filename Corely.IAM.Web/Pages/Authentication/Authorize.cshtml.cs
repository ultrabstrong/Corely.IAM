using Corely.IAM.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Services;
using Corely.IAM.Users.Providers;
using Corely.IAM.Web.Configuration;
using Corely.IAM.Web.Extensions;
using Corely.IAM.Web.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Corely.IAM.Web.Pages.Authentication;

public class AuthorizeModel(
    IOpenIdProviderService openIdProviderService,
    IAuthenticationService authenticationService,
    IUserContextProvider userContextProvider,
    IAuthCookieManager authCookieManager,
    IOptions<IAMWebOptions> options,
    TimeProvider timeProvider
) : PageModel
{
    public const string EXPIRED_MESSAGE =
        "This sign in has expired. Go back to the app and start again.";
    public const string FAILED_MESSAGE =
        "The app could not be signed in. Go back to the app and start again.";

    public AuthorizeView View { get; private set; } = AuthorizeView.Error;
    public string? ErrorMessage { get; private set; }
    public string? AppName { get; private set; }
    public string? Username { get; private set; }
    public string? AccountName { get; private set; }
    public string? ReturnUri { get; private set; }
    public string SwitchAccountUrl => AppRoutes.SelectAccount.WithReturnUrl(AppRoutes.Authorize);

    private string SignInUrl => AppRoutes.SignIn.WithReturnUrl(AppRoutes.Authorize);

    private OAuthAuthorizeCookie AuthorizeCookie =>
        HttpContext.RequestServices.GetRequiredService<OAuthAuthorizeCookie>();

    private IOAuthClientProvider ClientProvider =>
        HttpContext.RequestServices.GetRequiredService<IOAuthClientProvider>();

    public override void OnPageHandlerExecuting(PageHandlerExecutingContext context)
    {
        var headers = Response.Headers;
        headers.CacheControl = "no-store";
        headers.XFrameOptions = "DENY";
        headers.Append(HeaderNames.ContentSecurityPolicy, "frame-ancestors 'none'");
    }

    public async Task<IActionResult> OnGetAsync()
    {
        if (options.Value.OpenIdIssuer is not { } issuer)
            return NotFound();

        if (Request.Query.ContainsKey(OAuthAuthorizeRequest.CLIENT_ID_PARAMETER))
            return await StartAsync(OAuthAuthorizeRequest.FromQuery(Request.Query), issuer);

        return await ContinueAsync(issuer, issueWithoutConfirm: Request.IsSameOrigin());
    }

    public async Task<IActionResult> OnPostConfirmAsync()
    {
        if (options.Value.OpenIdIssuer is not { } issuer)
            return NotFound();

        return await ContinueAsync(issuer, issueWithoutConfirm: true);
    }

    public async Task<IActionResult> OnPostSignInAgainAsync()
    {
        var tokenId = Request.Cookies[AuthCookieManager.AUTH_TOKEN_ID_COOKIE];
        if (!string.IsNullOrWhiteSpace(tokenId))
            await authenticationService.SignOutAsync(new SignOutRequest(tokenId));
        authCookieManager.DeleteAuthCookies(Response.Cookies);

        return Redirect(SignInUrl);
    }

    private async Task<IActionResult> StartAsync(OAuthAuthorizeRequest request, string issuer)
    {
        var client = ClientProvider.Find(request.ClientId);
        if (request.Failure(client) is { } failure)
        {
            return failure.MayRedirect
                ? Redirect(request.ErrorRedirect(failure, issuer))
                : Error(failure.Description, StatusCodes.Status400BadRequest);
        }

        var context = userContextProvider.GetUserContext();
        var signedIn = context?.User is not null;
        if (request.Prompts.Contains(OAuthAuthorizeRequest.PROMPT_NONE))
        {
            var error =
                !signedIn ? OAuthAuthorizeFailure.LOGIN_REQUIRED
                : context!.CurrentAccount is null ? OAuthAuthorizeFailure.ACCOUNT_SELECTION_REQUIRED
                : OAuthAuthorizeFailure.INTERACTION_REQUIRED;
            return Redirect(
                request.ErrorRedirect(
                    new OAuthAuthorizeFailure(error, "The user must take part", MayRedirect: true),
                    issuer
                )
            );
        }

        var state = request.ToState(
            timeProvider.GetUtcNow().UtcDateTime,
            signedIn && request.MaxAgeSeconds is not null ? await SessionStartedUtcAsync() : null
        );
        AuthorizeCookie.Set(HttpContext, state);

        if (!signedIn)
        {
            return Redirect(
                request.Prompts.Contains(OAuthAuthorizeRequest.PROMPT_CREATE)
                    ? AppRoutes.Register.WithReturnUrl(AppRoutes.Authorize)
                    : SignInUrl
            );
        }
        if (state.RequireFreshSignIn)
            return Show(AuthorizeView.SignInAgain, client!);
        if (
            request.Prompts.Contains(OAuthAuthorizeRequest.PROMPT_SELECT_ACCOUNT)
            || context!.CurrentAccount is null
        )
            return Redirect(SwitchAccountUrl);

        return Show(AuthorizeView.Confirm, client!);
    }

    private async Task<IActionResult> ContinueAsync(string issuer, bool issueWithoutConfirm)
    {
        if (
            AuthorizeCookie.Read(HttpContext) is not { } state
            || ClientProvider.Find(state.ClientId) is not { } client
            || !client.Accepts(state.RedirectUri)
        )
            return Error(EXPIRED_MESSAGE);

        var context = userContextProvider.GetUserContext();
        if (context?.User is null)
            return Redirect(SignInUrl);
        if (context.CurrentAccount is null)
            return Redirect(SwitchAccountUrl);

        var fresh = state.IsFreshSignIn(await SessionStartedUtcAsync());
        if (state.RequireFreshSignIn && !fresh)
            return Show(AuthorizeView.SignInAgain, client);
        if (
            !issueWithoutConfirm
            || ((!fresh || state.RequireConsent) && HttpMethods.IsGet(Request.Method))
        )
            return Show(AuthorizeView.Confirm, client);

        var result = await openIdProviderService.IssueOAuthAuthorizationCodeAsync(
            new IssueOAuthAuthorizationCodeRequest(
                state.ClientId,
                state.RedirectUri,
                state.CodeChallenge,
                state.Scopes,
                state.Nonce
            )
        );
        if (
            result.ResultCode != IssueOAuthAuthorizationCodeResultCode.Success
            || result.Code is null
        )
            return Error(FAILED_MESSAGE);

        AuthorizeCookie.Delete(HttpContext);
        AppName = client.Name;
        ReturnUri = state.CodeRedirect(result.Code, issuer);
        View = AuthorizeView.Return;
        return Page();
    }

    private IActionResult Show(AuthorizeView view, OAuthNativeClient client)
    {
        var context = userContextProvider.GetUserContext();
        View = view;
        AppName = client.Name;
        Username = context?.User?.Username;
        AccountName = context?.CurrentAccount?.AccountName;
        return Page();
    }

    private IActionResult Error(string message, int statusCode = StatusCodes.Status200OK)
    {
        View = AuthorizeView.Error;
        ErrorMessage = message;
        Response.StatusCode = statusCode;
        return Page();
    }

    private async Task<DateTime?> SessionStartedUtcAsync()
    {
        var sessions = await authenticationService.ListSessionsAsync();
        return sessions.Data?.Items.FirstOrDefault(s => s.IsCurrentSession)?.StartedUtc;
    }
}
