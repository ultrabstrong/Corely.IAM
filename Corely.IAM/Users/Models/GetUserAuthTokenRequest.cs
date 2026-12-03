using Corely.IAM.Security.Models;

namespace Corely.IAM.Users.Models;

internal record GetUserAuthTokenRequest(
    Guid UserId,
    string DeviceId,
    Guid? AccountId = null,
    Guid? ContinuedTokenId = null,
    string? OAuthClientId = null,
    SessionDevice? Device = null,
    Guid? SessionId = null
);
