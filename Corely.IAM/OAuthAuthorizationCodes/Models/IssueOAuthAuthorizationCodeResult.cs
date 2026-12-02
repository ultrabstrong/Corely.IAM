namespace Corely.IAM.OAuthAuthorizationCodes.Models;

public record IssueOAuthAuthorizationCodeResult(
    IssueOAuthAuthorizationCodeResultCode ResultCode,
    string Message,
    string? Code
);
