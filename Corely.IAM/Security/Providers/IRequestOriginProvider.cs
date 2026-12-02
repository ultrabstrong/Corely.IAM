using Corely.IAM.Security.Models;

namespace Corely.IAM.Security.Providers;

public interface IRequestOriginProvider
{
    RequestOrigin GetRequestOrigin();
}
