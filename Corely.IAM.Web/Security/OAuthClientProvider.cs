using Corely.IAM.Web.Configuration;
using Microsoft.Extensions.Options;

namespace Corely.IAM.Web.Security;

internal sealed class OAuthClientProvider(IOptions<IAMWebOptions> options) : IOAuthClientProvider
{
    private readonly IAMWebOptions _options = options.Value;

    public OAuthNativeClient? Find(string? clientId) =>
        string.IsNullOrWhiteSpace(clientId)
            ? null
            : _options.OAuthNativeClients.FirstOrDefault(c =>
                string.Equals(c.ClientId, clientId, StringComparison.Ordinal)
            );
}
