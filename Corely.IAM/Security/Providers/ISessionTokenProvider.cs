using System.Linq.Expressions;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Models;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Security.Providers;

internal interface ISessionTokenProvider
{
    Task<IssuedSessionToken> IssueAsync(
        SessionTokenSubject subject,
        Guid tokenId,
        Guid sessionId,
        DateTime sessionStartedUtc,
        AuthTokenEntity? replacing = null
    );
    SessionTokenClaims? ReadClaims(string authToken, out UserAuthTokenValidationResultCode failure);
    Task<bool> IsActiveAsync(SessionTokenClaims claims);
    bool IsSignedBy(string authToken, IEnumerable<AsymmetricKeyEntity> signatureKeys);
    Task<SessionTokenRenewal> BeginRenewalAsync(string refreshToken);
    Task EndAsync(AuthTokenEntity token);
    Task<AuthTokenEntity?> FindContinuableAsync(Guid tokenId, Guid userId);
    Task<bool> ClaimReplacementAsync(AuthTokenEntity replaced, Guid replacementTokenId);
    Task<int> RevokeActiveAsync(Expression<Func<AuthTokenEntity, bool>> which);
    Task<List<AuthTokenEntity>> ListActiveAsync(Expression<Func<AuthTokenEntity, bool>> which);
    Task<int> DeleteExpiredAsync();
}
