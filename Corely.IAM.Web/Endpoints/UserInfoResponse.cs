using System.Text.Json.Serialization;
using Corely.IAM.Security.Models;

namespace Corely.IAM.Web.Endpoints;

internal sealed record UserInfoResponse(
    [property: JsonPropertyName("sub")] string Subject,
    [property: JsonPropertyName("preferred_username")] string PreferredUsername,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("email_verified")] bool EmailVerified
)
{
    internal static UserInfoResponse From(OpenIdUserInfo info) =>
        new(info.Subject.ToString(), info.PreferredUsername, info.Email, info.EmailVerified);
}
