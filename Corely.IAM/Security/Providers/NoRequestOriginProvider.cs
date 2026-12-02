using Corely.IAM.Security.Models;

namespace Corely.IAM.Security.Providers;

internal sealed class NoRequestOriginProvider : IRequestOriginProvider
{
    public RequestOrigin GetRequestOrigin() => RequestOrigin.None;
}
