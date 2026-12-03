using Corely.IAM.Models;
using Corely.IAM.Services;
using Corely.IAM.Users.Providers;
using Corely.IAM.Web.Configuration;
using Corely.IAM.Web.Extensions;
using Corely.IAM.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace Corely.IAM.Web.Pages.Authentication;

public class CreateAccountModel(
    IRegistrationService registrationService,
    IAuthenticationService authenticationService,
    IUserContextProvider userContextProvider,
    IAuthCookieManager authCookieManager,
    IOptions<IAMWebOptions> iamWebOptions
) : PageModel
{
    public string AccountName { get; set; } = string.Empty;

    public string? ErrorMessage { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public IActionResult OnGet()
    {
        ReturnUrl = ReturnUrl.AsLocalUrl();
        var userContext = userContextProvider.GetUserContext();
        if (userContext == null)
        {
            return Redirect(AppRoutes.SignIn);
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string accountName)
    {
        AccountName = accountName;
        ReturnUrl = ReturnUrl.AsLocalUrl();

        if (string.IsNullOrWhiteSpace(accountName))
        {
            ErrorMessage = "Account name is required.";
            return Page();
        }

        var createResult = await registrationService.RegisterAccountAsync(
            new RegisterAccountRequest(accountName, userContextProvider.GetUserContext()!.User!.Id)
        );

        if (createResult.ResultCode != RegisterAccountResultCode.Success)
        {
            ErrorMessage =
                createResult.ResultCode == RegisterAccountResultCode.AccountExistsError
                    ? $"An account named {accountName} already exists. Choose another name."
                    : "Failed to create account. Please try again.";
            return Page();
        }

        var switchResult = await authenticationService.SwitchAccountAsync(
            new SwitchAccountRequest(createResult.CreatedAccountId)
        );

        if (switchResult.ResultCode != SignInResultCode.Success)
        {
            return Redirect(AppRoutes.SelectAccount.WithReturnUrl(ReturnUrl));
        }

        authCookieManager.SetAuthCookies(
            Response.Cookies,
            switchResult.AuthToken!,
            switchResult.AuthTokenId!.Value,
            switchResult.RefreshToken!,
            switchResult.RefreshExpiresUtc!.Value,
            Request.IsHttps
        );

        return Redirect(ReturnUrl ?? iamWebOptions.Value.HomePath);
    }
}
