using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Web.Extensions;
using Microsoft.AspNetCore.Http;

namespace Corely.IAM.Web.Security;

internal sealed class HttpRequestOriginProvider(IHttpContextAccessor httpContextAccessor)
    : IRequestOriginProvider
{
    public RequestOrigin GetRequestOrigin()
    {
        var context = httpContextAccessor.HttpContext;
        if (context is null)
            return RequestOrigin.None;

        return new RequestOrigin(
            new UserAgent(context.Request.Headers.UserAgent.ToString()).Device,
            context.Connection.RemoteIpAddress?.DisplayText()
        );
    }
}
