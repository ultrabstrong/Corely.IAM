using Corely.IAM.Web.Configuration;

namespace Corely.IAM.WebApp;

public static class WebAppOpenId
{
    public const string ISSUER_KEY = "OpenId:Issuer";
    public const string CLIENTS_KEY = "OpenId:Clients";
    public const string TEST_CLIENT_ID = "corely-iam-test-app";
    public const string TEST_CLIENT_REDIRECT_URI = "http://127.0.0.1/callback";

    public static OAuthNativeClient TestClient { get; } =
        new(TEST_CLIENT_ID, "Test app", [TEST_CLIENT_REDIRECT_URI]);
}
