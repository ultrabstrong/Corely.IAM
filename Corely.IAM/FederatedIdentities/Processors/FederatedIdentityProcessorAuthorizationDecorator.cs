using Corely.IAM.FederatedIdentities.Models;
using Corely.IAM.IdentityProviders.Enums;
using Corely.IAM.IdentityProviders.Models;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.FederatedIdentities.Processors;

internal class FederatedIdentityProcessorAuthorizationDecorator(
    IFederatedIdentityProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IFederatedIdentityProcessor
{
    private const string UNAUTHORIZED = "Unauthorized";

    public Task<Guid?> FindUserIdAsync(string issuer, string subject) =>
        inner.FindUserIdAsync(issuer, subject);

    public async Task<LinkFederatedIdentityResult> LinkAsync(
        Guid userId,
        ExternalIdentity identity
    ) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.LinkAsync(userId, identity)
            : new(LinkFederatedIdentityResultCode.UnauthorizedError, UNAUTHORIZED);

    public Task<LinkFederatedIdentityResult> LinkToNewUserAsync(
        Guid userId,
        ExternalIdentity identity
    ) => inner.LinkToNewUserAsync(userId, identity);

    public async Task<UnlinkFederatedIdentityResult> UnlinkAsync(
        Guid userId,
        IdentityProviderType type
    ) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.UnlinkAsync(userId, type)
            : new(UnlinkFederatedIdentityResultCode.UnauthorizedError, UNAUTHORIZED);

    public async Task<IReadOnlyList<LinkedIdentity>> ListAsync(Guid userId) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId) ? await inner.ListAsync(userId) : [];

    public async Task<bool> RecordReauthenticationAsync(
        Guid userId,
        ExternalIdentity identity,
        Guid sessionId
    ) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
        && await inner.RecordReauthenticationAsync(userId, identity, sessionId);

    public async Task<bool> ConsumeReauthenticationAsync(Guid userId, Guid sessionId) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
        && await inner.ConsumeReauthenticationAsync(userId, sessionId);

    public Task<bool> HasAnyAsync(Guid userId) => inner.HasAnyAsync(userId);

    public Task<int> CountSoleSignInUsersAsync(IdentityProviderType type) =>
        inner.CountSoleSignInUsersAsync(type);
}
