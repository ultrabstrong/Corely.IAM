using System.Text.Json;
using Corely.IAM.Web.Endpoints;

namespace Corely.IAM.Web.UnitTests.Endpoints;

public class OpenIdDiscoveryDocumentTests
{
    private const string ISSUER = "https://auth.example.com";

    private static JsonElement Json() =>
        JsonSerializer.SerializeToElement(OpenIdDiscoveryDocument.For(ISSUER));

    private static string[] Strings(JsonElement json, string name) =>
        [.. json.GetProperty(name).EnumerateArray().Select(e => e.GetString()!)];

    [Fact]
    public void For_BuildsTheEndpointsFromTheIssuer()
    {
        var json = Json();

        Assert.Equal(ISSUER, json.GetProperty("issuer").GetString());
        Assert.Equal(
            $"{ISSUER}/oauth/authorize",
            json.GetProperty("authorization_endpoint").GetString()
        );
        Assert.Equal($"{ISSUER}/oauth/token", json.GetProperty("token_endpoint").GetString());
        Assert.Equal($"{ISSUER}/oauth/userinfo", json.GetProperty("userinfo_endpoint").GetString());
        Assert.Equal($"{ISSUER}/oauth/jwks", json.GetProperty("jwks_uri").GetString());
    }

    [Fact]
    public void For_DescribesWhatIsSupported()
    {
        var json = Json();

        Assert.Equal(["code"], Strings(json, "response_types_supported"));
        Assert.Equal(
            ["authorization_code", "refresh_token"],
            Strings(json, "grant_types_supported")
        );
        Assert.Equal(["S256"], Strings(json, "code_challenge_methods_supported"));
        Assert.Equal(["public"], Strings(json, "subject_types_supported"));
        Assert.Equal(["RS256"], Strings(json, "id_token_signing_alg_values_supported"));
        Assert.Equal(
            ["openid", "profile", "email", "offline_access"],
            Strings(json, "scopes_supported")
        );
        Assert.Equal(["none"], Strings(json, "token_endpoint_auth_methods_supported"));
        Assert.Equal(
            ["none", "login", "select_account", "create", "consent"],
            Strings(json, "prompt_values_supported")
        );
        Assert.True(
            json.GetProperty("authorization_response_iss_parameter_supported").GetBoolean()
        );
        Assert.Contains("email_verified", Strings(json, "claims_supported"));
    }
}
