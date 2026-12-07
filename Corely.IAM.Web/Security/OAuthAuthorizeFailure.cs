namespace Corely.IAM.Web.Security;

internal sealed record OAuthAuthorizeFailure(string Error, string Description, bool MayRedirect)
{
    public const string INVALID_REQUEST = "invalid_request";
    public const string UNSUPPORTED_RESPONSE_TYPE = "unsupported_response_type";
    public const string REQUEST_NOT_SUPPORTED = "request_not_supported";
    public const string REQUEST_URI_NOT_SUPPORTED = "request_uri_not_supported";
    public const string LOGIN_REQUIRED = "login_required";
    public const string ACCOUNT_SELECTION_REQUIRED = "account_selection_required";
    public const string INTERACTION_REQUIRED = "interaction_required";
}
