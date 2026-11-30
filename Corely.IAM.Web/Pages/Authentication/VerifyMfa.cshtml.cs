using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Services;
using Corely.IAM.Users.Enums;
using Corely.IAM.Web.Extensions;
using Corely.IAM.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SignInResult = Corely.IAM.Models.SignInResult;

namespace Corely.IAM.Web.Pages.Authentication;

public class VerifyMfaModel(
    IAuthenticationService authenticationService,
    IPostAuthenticationFlowService postAuthenticationFlowService
) : PageModel
{
    internal const string CHALLENGE_TEMP_DATA_KEY = "MfaChallengeToken";
    internal const string HAS_PASSKEY_TEMP_DATA_KEY = "MfaHasPasskey";
    internal const string PASSKEY_FIRST_TEMP_DATA_KEY = "MfaPasskeyFirst";

    [BindProperty]
    public string Code { get; set; } = string.Empty;

    [BindProperty]
    public string MfaChallengeToken { get; set; } = string.Empty;

    [BindProperty]
    public string? ReturnUrl { get; set; }

    [BindProperty]
    public bool HasPasskey { get; set; }

    [BindProperty]
    public bool PasskeyFirst { get; set; }

    [BindProperty]
    public string? PasskeyAssertionJson { get; set; }

    public string? ErrorMessage { get; set; }

    public static IActionResult RedirectFor(PageModel page, SignInResult result, string? returnUrl)
    {
        page.TempData[CHALLENGE_TEMP_DATA_KEY] = result.MfaChallengeToken;
        page.TempData[HAS_PASSKEY_TEMP_DATA_KEY] = result.SecondFactors?.Passkey == true;
        page.TempData[PASSKEY_FIRST_TEMP_DATA_KEY] =
            result.SecondFactors?.First == SecondFactor.Passkey;
        page.TempData[SignInModel.RETURN_URL_TEMP_DATA_KEY] = returnUrl;
        return new RedirectResult(AppRoutes.VerifyMfa);
    }

    public IActionResult OnGet()
    {
        var token = TempData[CHALLENGE_TEMP_DATA_KEY] as string;
        if (string.IsNullOrWhiteSpace(token))
        {
            return Redirect(AppRoutes.SignIn);
        }

        MfaChallengeToken = token;
        HasPasskey = TempData[HAS_PASSKEY_TEMP_DATA_KEY] as bool? == true;
        PasskeyFirst = HasPasskey && TempData[PASSKEY_FIRST_TEMP_DATA_KEY] as bool? == true;
        ReturnUrl = (TempData[SignInModel.RETURN_URL_TEMP_DATA_KEY] as string).AsLocalUrl();
        return Page();
    }

    public async Task<IActionResult> OnPostPasskeyOptionsAsync()
    {
        if (string.IsNullOrWhiteSpace(MfaChallengeToken))
            return BadRequest();

        var result = await authenticationService.StartPasskeyMfaAsync(
            new StartPasskeyMfaRequest(MfaChallengeToken)
        );
        return result.ResultCode == StartPasskeyVerificationResultCode.Success
            ? Content(result.OptionsJson!, "application/json")
            : BadRequest();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (string.IsNullOrWhiteSpace(MfaChallengeToken))
        {
            return Redirect(AppRoutes.SignIn);
        }

        var assertion = PasskeyAssertionJson.ToPasskeyAssertion();
        if (assertion == null && string.IsNullOrWhiteSpace(Code))
        {
            ErrorMessage = string.IsNullOrWhiteSpace(PasskeyAssertionJson)
                ? "Please enter a code."
                : "The passkey could not be read. Please try again.";
            return Page();
        }

        var result = await authenticationService.VerifyMfaAsync(
            assertion != null
                ? new VerifyMfaRequest(MfaChallengeToken, null, assertion)
                : new VerifyMfaRequest(MfaChallengeToken, Code.Trim())
        );

        if (result.ResultCode == SignInResultCode.MfaChallengeExpiredError)
        {
            TempData["ErrorMessage"] = "Your MFA session has expired. Please sign in again.";
            return Redirect(AppRoutes.SignIn);
        }

        if (result.ResultCode == SignInResultCode.EmailVerificationRequiredChallenge)
            return VerifyEmailModel.RedirectFor(this, result, ReturnUrl.AsLocalUrl());

        if (result.ResultCode != SignInResultCode.Success)
        {
            ErrorMessage = result.ResultCode switch
            {
                SignInResultCode.InvalidMfaCodeError when assertion != null =>
                    "That passkey could not be verified. Please try again.",
                SignInResultCode.InvalidMfaCodeError => "Invalid code. Please try again.",
                _ => result.Message ?? "Verification failed.",
            };
            return Page();
        }

        return await postAuthenticationFlowService.CompleteSignInAsync(
            HttpContext,
            result,
            ReturnUrl.AsLocalUrl()
        );
    }
}
