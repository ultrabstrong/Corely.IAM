using Corely.Common.Extensions;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Web.Extensions;
using Microsoft.AspNetCore.Http;

namespace Corely.IAM.Web.Security;

internal sealed class HttpRequestOriginProvider(IHttpContextAccessor httpContextAccessor)
    : IRequestOriginProvider
{
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor.ThrowIfNull(
        nameof(httpContextAccessor)
    );

    public RequestOrigin GetRequestOrigin()
    {
        var context = _httpContextAccessor.HttpContext;
        if (context is null)
            return RequestOrigin.None;

        return new RequestOrigin(
            new UserAgent(context.Request.Headers.UserAgent.ToString()).Device,
            context.Connection.RemoteIpAddress?.DisplayText()
        );
    }
}
