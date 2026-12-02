using Corely.IAM.OAuthAuthorizationCodes.Entities;
using Corely.IAM.OAuthAuthorizationCodes.Models;

namespace Corely.IAM.OAuthAuthorizationCodes.Mappers;

internal static class OAuthAuthorizationCodeMapper
{
    extension(IssueOAuthAuthorizationCodeRequest request)
    {
        public OAuthAuthorizationCodeEntity ToEntity(
            Guid id,
            Guid userId,
            Guid accountId,
            string codeHash,
            string? device,
            DateTime authenticatedUtc,
            DateTime expiresUtc
        ) =>
            new()
            {
                Id = id,
                UserId = userId,
                AccountId = accountId,
                OAuthClientId = request.OAuthClientId,
                RedirectUri = request.RedirectUri,
                CodeHash = codeHash,
                CodeChallenge = request.CodeChallenge,
                Scope = request.ScopeValue,
                Nonce = request.Nonce,
                Device = device,
                AuthenticatedUtc = authenticatedUtc,
                ExpiresUtc = expiresUtc,
            };
    }

    extension(OAuthAuthorizationCodeEntity entity)
    {
        public IReadOnlyList<string> Scopes() =>
            entity.Scope.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }
}
