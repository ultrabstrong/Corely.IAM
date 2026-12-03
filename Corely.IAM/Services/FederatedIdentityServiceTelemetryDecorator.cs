using Corely.IAM.Extensions;
using Corely.IAM.FederatedIdentities.Models;
using Corely.IAM.IdentityProviders.Enums;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class FederatedIdentityServiceTelemetryDecorator(
    IFederatedIdentityService inner,
    ILogger<FederatedIdentityServiceTelemetryDecorator> logger
) : IFederatedIdentityService
{
    public async Task<AuthMethodsResult> GetAuthMethodsAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedIdentityService),
            inner.GetAuthMethodsAsync,
            logResult: true
        );

    public async Task<UnlinkFederatedIdentityResult> UnlinkFederatedIdentityAsync(
        IdentityProviderType type
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedIdentityService),
            new { type },
            () => inner.UnlinkFederatedIdentityAsync(type),
            logResult: true
        );
}
