using System.Text.Json.Serialization;

namespace Corely.IAM.Web.Endpoints;

internal sealed record TokenErrorResponse(
    [property: JsonPropertyName("error")] string Error,
    [property: JsonPropertyName("error_description")] string Description
)
{
    public const string INVALID_REQUEST = "invalid_request";
    public const string INVALID_GRANT = "invalid_grant";
    public const string INVALID_CLIENT = "invalid_client";
    public const string UNSUPPORTED_GRANT_TYPE = "unsupported_grant_type";
}
