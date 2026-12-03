using Corely.IAM.Extensions;
using Corely.IAM.FederatedIdentities.Models;
using Corely.IAM.IdentityProviders.Enums;
using Corely.IAM.IdentityProviders.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.FederatedIdentities.Processors;

internal class FederatedIdentityProcessorTelemetryDecorator(
    IFederatedIdentityProcessor inner,
    ILogger<FederatedIdentityProcessorTelemetryDecorator> logger
) : IFederatedIdentityProcessor
{
    public async Task<Guid?> FindUserIdAsync(string issuer, string subject) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedIdentityProcessor),
            new { issuer },
            () => inner.FindUserIdAsync(issuer, subject),
            logResult: true
        );

    public async Task<LinkFederatedIdentityResult> LinkAsync(
        Guid userId,
        ExternalIdentity identity
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedIdentityProcessor),
            new { userId, identity.Type },
            () => inner.LinkAsync(userId, identity),
            logResult: true
        );

    public async Task<LinkFederatedIdentityResult> LinkToNewUserAsync(
        Guid userId,
        ExternalIdentity identity
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedIdentityProcessor),
            new { userId, identity.Type },
            () => inner.LinkToNewUserAsync(userId, identity),
            logResult: true
        );

    public async Task<UnlinkFederatedIdentityResult> UnlinkAsync(
        Guid userId,
        IdentityProviderType type
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedIdentityProcessor),
            new { userId, type },
            () => inner.UnlinkAsync(userId, type),
            logResult: true
        );

    public async Task<IReadOnlyList<LinkedIdentity>> ListAsync(Guid userId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedIdentityProcessor),
            new { userId },
            () => inner.ListAsync(userId),
            logResult: true
        );

    public async Task<bool> RecordReauthenticationAsync(
        Guid userId,
        ExternalIdentity identity,
        Guid sessionId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedIdentityProcessor),
            new { userId, identity.Type },
            () => inner.RecordReauthenticationAsync(userId, identity, sessionId),
            logResult: true
        );

    public async Task<bool> ConsumeReauthenticationAsync(Guid userId, Guid sessionId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedIdentityProcessor),
            new { userId },
            () => inner.ConsumeReauthenticationAsync(userId, sessionId),
            logResult: true
        );

    public async Task<bool> HasAnyAsync(Guid userId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedIdentityProcessor),
            new { userId },
            () => inner.HasAnyAsync(userId),
            logResult: true
        );

    public async Task<int> CountSoleSignInUsersAsync(IdentityProviderType type) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(FederatedIdentityProcessor),
            new { type },
            () => inner.CountSoleSignInUsersAsync(type),
            logResult: true
        );
}
