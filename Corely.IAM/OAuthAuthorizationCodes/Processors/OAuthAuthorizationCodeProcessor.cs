using System.IdentityModel.Tokens.Jwt;
using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Extensions;
using Corely.IAM.OAuthAuthorizationCodes.Entities;
using Corely.IAM.OAuthAuthorizationCodes.Mappers;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models.Extensions;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Mappers;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Providers;
using Corely.IAM.Validators;
using Corely.Security.Hashing.Factories;
using Corely.Security.Secrets;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.OAuthAuthorizationCodes.Processors;

internal class OAuthAuthorizationCodeProcessor(
    IRepo<OAuthAuthorizationCodeEntity> codeRepo,
    IReadonlyRepo<AuthTokenEntity> authTokenRepo,
    IAuthenticationProvider authenticationProvider,
    ISessionTokenProvider sessionTokenProvider,
    IIdTokenProvider idTokenProvider,
    IUserContextProvider userContextProvider,
    IRequestOriginProvider requestOriginProvider,
    IValidationProvider validationProvider,
    IHashProviderFactory hashProviderFactory,
    IamHashCodes hashCodes,
    ISecretProvider secretProvider,
    TimeProvider timeProvider,
    ILogger<OAuthAuthorizationCodeProcessor> logger
) : IOAuthAuthorizationCodeProcessor
{
    public async Task<IssueOAuthAuthorizationCodeResult> IssueAsync(
        IssueOAuthAuthorizationCodeRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        var validation = validationProvider.ValidateAndLog(request);
        if (!validation.IsValid)
        {
            return new IssueOAuthAuthorizationCodeResult(
                IssueOAuthAuthorizationCodeResultCode.ValidationError,
                validation.Message,
                null
            );
        }

        var context = userContextProvider.GetUserContext();
        if (context?.User is not { } user)
        {
            return new IssueOAuthAuthorizationCodeResult(
                IssueOAuthAuthorizationCodeResultCode.UnauthorizedError,
                "A signed in user is required",
                null
            );
        }

        if (context.CurrentAccount is not { } account)
        {
            return new IssueOAuthAuthorizationCodeResult(
                IssueOAuthAuthorizationCodeResultCode.NoAccountError,
                "An account must be chosen before an app can be signed in",
                null
            );
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var browserSession = context.AuthTokenId is { } tokenId
            ? await authTokenRepo.GetAsync(t => t.Id == tokenId)
            : null;
        var device = requestOriginProvider.GetRequestOrigin().Device;
        var secret = secretProvider.CreateSecret();
        var entity = request.ToEntity(
            Guid.CreateVersion7(),
            user.Id,
            account.Id,
            secret
                .ToHashedValueFromPlainText(hashProviderFactory, hashCodes.TokenHashCode)
                .ToHashString()!,
            device is not null && validationProvider.ValidateAndLog(device).IsValid
                ? device.ToStoredValue()
                : null,
            browserSession?.SessionStartedUtc ?? now,
            now.AddSeconds(OAuthAuthorizationCodeEntity.CODE_TTL_SECONDS)
        );
        await codeRepo.CreateAsync(entity);

        logger.LogInformation(
            "Issued authorization code {CodeId} for user {UserId} in account {AccountId} to client {ClientId}",
            entity.Id,
            user.Id,
            account.Id,
            request.OAuthClientId
        );
        return new IssueOAuthAuthorizationCodeResult(
            IssueOAuthAuthorizationCodeResultCode.Success,
            string.Empty,
            new OAuthAuthorizationCode(entity.Id, secret).ToString()
        );
    }

    public async Task<RedeemOAuthAuthorizationCodeResult> RedeemAsync(
        RedeemOAuthAuthorizationCodeRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        if (
            string.IsNullOrWhiteSpace(request.OAuthClientId)
            || string.IsNullOrWhiteSpace(request.RedirectUri)
            || string.IsNullOrWhiteSpace(request.CodeVerifier)
            || string.IsNullOrWhiteSpace(request.Issuer)
        )
        {
            return RedeemOAuthAuthorizationCodeResult.Failed(
                RedeemOAuthAuthorizationCodeResultCode.ValidationError,
                "The client, redirect URI, code verifier and issuer are required"
            );
        }

        var validation = validationProvider.ValidateAndLog(request);
        if (!validation.IsValid)
        {
            return RedeemOAuthAuthorizationCodeResult.Failed(
                RedeemOAuthAuthorizationCodeResultCode.ValidationError,
                validation.Message
            );
        }

        if (!OAuthAuthorizationCode.TryParse(request.Code, out var code))
            return Refused(RedeemOAuthAuthorizationCodeResultCode.InvalidCodeError, null);

        var entity = await codeRepo.GetAsync(c => c.Id == code.Id);
        if (
            entity is null
            || !entity.CodeHash.ToHashedValue(hashProviderFactory).Verify(code.Secret)
        )
            return Refused(RedeemOAuthAuthorizationCodeResultCode.InvalidCodeError, code.Id);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (entity.RedeemedUtc is not null)
        {
            await EndSessionsOfAsync(entity.Id);
            return Refused(
                RedeemOAuthAuthorizationCodeResultCode.CodeAlreadyRedeemedError,
                entity.Id
            );
        }

        if (entity.ExpiresUtc <= now)
            return Refused(RedeemOAuthAuthorizationCodeResultCode.CodeExpiredError, entity.Id);
        if (!string.Equals(entity.OAuthClientId, request.OAuthClientId, StringComparison.Ordinal))
            return Refused(RedeemOAuthAuthorizationCodeResultCode.ClientMismatchError, entity.Id);
        if (!string.Equals(entity.RedirectUri, request.RedirectUri, StringComparison.Ordinal))
            return Refused(
                RedeemOAuthAuthorizationCodeResultCode.RedirectUriMismatchError,
                entity.Id
            );
        if (!request.CodeVerifier.IsPkceS256VerifierFor(entity.CodeChallenge))
            return Refused(RedeemOAuthAuthorizationCodeResultCode.VerifierMismatchError, entity.Id);

        var issued = await authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(
                entity.UserId,
                request.SessionDeviceId() ?? Guid.CreateVersion7().ToString(),
                entity.AccountId,
                OAuthClientId: entity.OAuthClientId,
                Device: SessionDevice.FromStoredValue(entity.Device),
                SessionId: entity.Id
            )
        );
        if (issued.ResultCode != UserAuthTokenResultCode.Success)
        {
            return Refused(issued.ResultCode.ToRedeemOAuthAuthorizationCodeResultCode(), entity.Id);
        }

        var tokenId = issued.TokenId;
        var claimed = await codeRepo.ExecuteUpdateAsync(
            c => c.Id == entity.Id && c.RedeemedUtc == null,
            s => s.SetProperty(c => c.RedeemedUtc, now).SetProperty(c => c.AuthTokenId, tokenId)
        );
        if (claimed == 0)
        {
            await EndSessionsOfAsync(entity.Id);
            return Refused(
                RedeemOAuthAuthorizationCodeResultCode.CodeAlreadyRedeemedError,
                entity.Id
            ) with
            {
                UserId = entity.UserId,
                ReplacedSessions = issued.ReplacedSessions,
            };
        }

        var scopes = entity.Scopes();
        var idToken = scopes.Contains(IssueOAuthAuthorizationCodeRequest.OPENID_SCOPE)
            ? await idTokenProvider.WriteAsync(
                new IdTokenSubject(
                    issued.User!,
                    request.Issuer,
                    entity.OAuthClientId,
                    entity.Nonce,
                    entity.AuthenticatedUtc,
                    new JwtSecurityTokenHandler().ReadJwtToken(issued.Token).ValidTo,
                    scopes
                )
            )
            : null;

        logger.LogInformation(
            "Redeemed authorization code {CodeId} for client {ClientId} as session token {TokenId}, replacing {Replaced} earlier session token(s) of the device",
            entity.Id,
            entity.OAuthClientId,
            issued.TokenId,
            issued.ReplacedSessions
        );
        return new RedeemOAuthAuthorizationCodeResult(
            RedeemOAuthAuthorizationCodeResultCode.Success,
            string.Empty,
            issued.Token,
            issued.RefreshToken,
            issued.RefreshExpiresUtc,
            idToken,
            scopes
        )
        {
            UserId = entity.UserId,
            ReplacedSessions = issued.ReplacedSessions,
        };
    }

    private async Task EndSessionsOfAsync(Guid codeId)
    {
        var revoked = await sessionTokenProvider.RevokeActiveAsync(t => t.SessionId == codeId);
        logger.LogWarning(
            "Authorization code {CodeId} was presented again; ended its session, revoking {Count} token(s)",
            codeId,
            revoked
        );
    }

    private RedeemOAuthAuthorizationCodeResult Refused(
        RedeemOAuthAuthorizationCodeResultCode resultCode,
        Guid? codeId
    )
    {
        logger.LogInformation(
            "Authorization code {CodeId} refused: {ResultCode}",
            codeId,
            resultCode
        );
        return RedeemOAuthAuthorizationCodeResult.Failed(
            resultCode,
            "The authorization code is invalid"
        );
    }
}
