using System.Text.Json.Serialization;
using Corely.IAM.Security.Models;

namespace Corely.IAM.Users.Models;

public record UpdateUserRequest(Guid UserId, string Username, string Email)
{
    [JsonIgnore]
    public AccountKeyProof? Proof { get; init; }
}
