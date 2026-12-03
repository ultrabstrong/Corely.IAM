using Corely.IAM.BasicAuths.Models;
using Corely.IAM.Extensions;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.BasicAuths.Processors;

internal class BasicAuthProcessorTelemetryDecorator(
    IBasicAuthProcessor inner,
    ILogger<BasicAuthProcessorTelemetryDecorator> logger
) : IBasicAuthProcessor
{
    public async Task<CreateBasicAuthResult> CreateBasicAuthAsync(CreateBasicAuthRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(BasicAuthProcessor),
            request,
            () => inner.CreateBasicAuthAsync(request),
            logResult: true
        );

    public async Task<UpdateBasicAuthResult> UpdateBasicAuthAsync(UpdateBasicAuthRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(BasicAuthProcessor),
            request,
            () => inner.UpdateBasicAuthAsync(request),
            logResult: true
        );

    public async Task<VerifyBasicAuthResult> VerifyBasicAuthAsync(VerifyBasicAuthRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(BasicAuthProcessor),
            request,
            () => inner.VerifyBasicAuthAsync(request),
            logResult: true
        );

    public async Task<DeleteBasicAuthResult> DeleteBasicAuthAsync(Guid userId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(BasicAuthProcessor),
            new { userId },
            () => inner.DeleteBasicAuthAsync(userId),
            logResult: true
        );
}
