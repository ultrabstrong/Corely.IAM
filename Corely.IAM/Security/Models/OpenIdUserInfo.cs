namespace Corely.IAM.Security.Models;

public record OpenIdUserInfo(
    Guid Subject,
    string PreferredUsername,
    string Email,
    bool EmailVerified
);
