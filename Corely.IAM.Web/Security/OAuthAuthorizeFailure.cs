namespace Corely.IAM.Web.Security;

internal sealed record OAuthAuthorizeFailure(string Error, string Description, bool MayRedirect)
{
    public const string INVALID_REQUEST = "invalid_request";
    public const string UNSUPPORTED_RESPONSE_TYPE = "unsupported_response_type";
    public const string INVALID_SCOPE = "invalid_scope";
    public const string LOGIN_REQUIRED = "login_required";
    public const string ACCOUNT_SELECTION_REQUIRED = "account_selection_required";
    public const string INTERACTION_REQUIRED = "interaction_required";
}
