using Corely.IAM.Users.Models;

namespace Corely.IAM.Security.Models;

internal sealed record IdTokenSubject(
    User User,
    string Issuer,
    string Audience,
    string? Nonce,
    DateTime AuthenticatedUtc,
    DateTime ExpiresUtc,
    IReadOnlyList<string> Scopes
);
