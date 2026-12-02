using Corely.IAM.Web.Configuration;

namespace Corely.IAM.Web.Security;

internal interface IOAuthClientProvider
{
    OAuthNativeClient? Find(string? clientId);
}
