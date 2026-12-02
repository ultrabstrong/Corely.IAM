namespace Corely.IAM.Web;

public static class AppRoutes
{
    public const string SignIn = "/signin";
    public const string Register = "/register";
    public const string SignOut = "/signout";
    public const string SelectAccount = "/select-account";
    public const string SwitchAccount = "/switch-account";
    public const string CreateAccount = "/create-account";
    public const string VerifyMfa = "/verify-mfa";
    public const string VerifyEmail = "/verify-email";
    public const string ConfirmEmail = "/confirm-email";
    public const string FederatedSignInStart = "/signin/start";
    public const string FederatedSignInCallback = "/signin/callback";
    public const string Authorize = "/oauth/authorize";

    public const string Privacy = "/privacy";
    public const string Terms = "/terms";
}
