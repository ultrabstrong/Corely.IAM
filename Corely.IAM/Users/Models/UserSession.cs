using Corely.IAM.Security.Models;

namespace Corely.IAM.Users.Models;

public record UserSession(
    Guid SessionId,
    string DeviceId,
    Guid? SignedInAccountId,
    DateTime IssuedUtc,
    DateTime ExpiresUtc,
    bool IsCurrentSession
)
{
    public string? OAuthClientId { get; init; }
    public DateTime StartedUtc { get; init; }
    public SessionDevice? Device { get; init; }
    public string? IpAddress { get; init; }
}
