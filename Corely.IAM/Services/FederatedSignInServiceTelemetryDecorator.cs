using Corely.IAM.Extensions;
using Corely.IAM.IdentityProviders.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class FederatedSignInServiceTelemetryDecorator(
    IFederatedSignInService inner,
    ILogger<FederatedSignInServiceTelemetryDecorator> logger
) : IFederatedSignInService
{
    public async Task<IReadOnlyList<IdentityProviderOption>> ListIdentityProvidersAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedSignInService),
            inner.ListIdentityProvidersAsync,
            logResult: true
        );

    public async Task<StartFederatedSignInResult> StartFederatedSignInAsync(
        StartFederatedSignInRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedSignInService),
            new { request.Type, request.Purpose },
            () => inner.StartFederatedSignInAsync(request)
        );

    public async Task<CompleteFederatedSignInResult> CompleteFederatedSignInAsync(
        CompleteFederatedSignInRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedSignInService),
            new { request.Type, request.Purpose },
            () => inner.CompleteFederatedSignInAsync(request)
        );
}
