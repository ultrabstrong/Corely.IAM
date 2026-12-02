using Corely.IAM.Security.Models;

namespace Corely.IAM.Security.Providers;

internal interface IIdTokenProvider
{
    Task<string> WriteAsync(IdTokenSubject subject);
}
