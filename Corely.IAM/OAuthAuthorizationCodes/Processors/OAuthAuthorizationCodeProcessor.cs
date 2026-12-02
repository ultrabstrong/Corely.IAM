using System.IdentityModel.Tokens.Jwt;
using Corely.Common.Extensions;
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
    private readonly IRepo<OAuthAuthorizationCodeEntity> _codeRepo = codeRepo.ThrowIfNull(
        nameof(codeRepo)
    );
    private readonly IReadonlyRepo<AuthTokenEntity> _authTokenRepo = authTokenRepo.ThrowIfNull(
        nameof(authTokenRepo)
    );
    private readonly IAuthenticationProvider _authenticationProvider =
        authenticationProvider.ThrowIfNull(nameof(authenticationProvider));
    private readonly ISessionTokenProvider _sessionTokenProvider = sessionTokenProvider.ThrowIfNull(
        nameof(sessionTokenProvider)
    );
    private readonly IIdTokenProvider _idTokenProvider = idTokenProvider.ThrowIfNull(
        nameof(idTokenProvider)
    );
    private readonly IUserContextProvider _userContextProvider = userContextProvider.ThrowIfNull(
        nameof(userContextProvider)
    );
    private readonly IRequestOriginProvider _requestOriginProvider =
        requestOriginProvider.ThrowIfNull(nameof(requestOriginProvider));
    private readonly IValidationProvider _validationProvider = validationProvider.ThrowIfNull(
        nameof(validationProvider)
    );
    private readonly IHashProviderFactory _hashProviderFactory = hashProviderFactory.ThrowIfNull(
        nameof(hashProviderFactory)
    );
    private readonly IamHashCodes _hashCodes = hashCodes.ThrowIfNull(nameof(hashCodes));
    private readonly ISecretProvider _secretProvider = secretProvider.ThrowIfNull(
        nameof(secretProvider)
    );
    private readonly TimeProvider _timeProvider = timeProvider.ThrowIfNull(nameof(timeProvider));
    private readonly ILogger<OAuthAuthorizationCodeProcessor> _logger = logger.ThrowIfNull(
        nameof(logger)
    );

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    public async Task<IssueOAuthAuthorizationCodeResult> IssueAsync(
        IssueOAuthAuthorizationCodeRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        var validation = _validationProvider.ValidateAndLog(request);
        if (!validation.IsValid)
        {
            return new IssueOAuthAuthorizationCodeResult(
                IssueOAuthAuthorizationCodeResultCode.ValidationError,
                validation.Message,
                null
            );
        }

        var context = _userContextProvider.GetUserContext();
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

        var now = UtcNow;
        var browserSession = context.AuthTokenId is { } tokenId
            ? await _authTokenRepo.GetAsync(t => t.Id == tokenId)
            : null;
        var device = _requestOriginProvider.GetRequestOrigin().Device;
        var secret = _secretProvider.CreateSecret();
        var entity = request.ToEntity(
            Guid.CreateVersion7(),
            user.Id,
            account.Id,
            secret
                .ToHashedValueFromPlainText(_hashProviderFactory, _hashCodes.TokenHashCode)
                .ToHashString()!,
            device is not null && _validationProvider.ValidateAndLog(device).IsValid
                ? device.ToStoredValue()
                : null,
            browserSession?.SessionStartedUtc ?? now,
            now.AddSeconds(OAuthAuthorizationCodeEntity.CODE_TTL_SECONDS)
        );
        await _codeRepo.CreateAsync(entity);

        _logger.LogInformation(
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

        if (!OAuthAuthorizationCode.TryParse(request.Code, out var code))
            return Refused(RedeemOAuthAuthorizationCodeResultCode.InvalidCodeError, null);

        var entity = await _codeRepo.GetAsync(c => c.Id == code.Id);
        if (
            entity is null
            || !entity.CodeHash.ToHashedValue(_hashProviderFactory).Verify(code.Secret)
        )
            return Refused(RedeemOAuthAuthorizationCodeResultCode.InvalidCodeError, code.Id);

        var now = UtcNow;
        if (entity.RedeemedUtc is not null)
        {
            await EndSessionCreatedByAsync(entity);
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

        var claimed = await _codeRepo.ExecuteUpdateAsync(
            c => c.Id == entity.Id && c.RedeemedUtc == null,
            s => s.SetProperty(c => c.RedeemedUtc, now)
        );
        if (claimed == 0)
            return Refused(
                RedeemOAuthAuthorizationCodeResultCode.CodeAlreadyRedeemedError,
                entity.Id
            );

        var issued = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(
                entity.UserId,
                Guid.CreateVersion7().ToString(),
                entity.AccountId,
                OAuthClientId: entity.OAuthClientId,
                Device: SessionDevice.FromStoredValue(entity.Device)
            )
        );
        if (issued.ResultCode != UserAuthTokenResultCode.Success)
        {
            return Refused(issued.ResultCode.ToRedeemOAuthAuthorizationCodeResultCode(), entity.Id);
        }

        var tokenId = issued.TokenId;
        await _codeRepo.ExecuteUpdateAsync(
            c => c.Id == entity.Id,
            s => s.SetProperty(c => c.AuthTokenId, tokenId)
        );

        var scopes = entity.Scopes();
        var idToken = scopes.Contains(IssueOAuthAuthorizationCodeRequest.OPENID_SCOPE)
            ? await _idTokenProvider.WriteAsync(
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

        _logger.LogInformation(
            "Redeemed authorization code {CodeId} for client {ClientId} as session token {TokenId}",
            entity.Id,
            entity.OAuthClientId,
            issued.TokenId
        );
        return new RedeemOAuthAuthorizationCodeResult(
            RedeemOAuthAuthorizationCodeResultCode.Success,
            string.Empty,
            issued.Token,
            issued.RefreshToken,
            issued.RefreshExpiresUtc,
            idToken,
            scopes
        );
    }

    private async Task EndSessionCreatedByAsync(OAuthAuthorizationCodeEntity entity)
    {
        if (entity.AuthTokenId is not { } tokenId)
            return;

        var token = await _authTokenRepo.GetAsync(t => t.Id == tokenId);
        if (token is null)
            return;

        var revoked = await _sessionTokenProvider.RevokeActiveAsync(t =>
            t.SessionId == token.SessionId
        );
        _logger.LogWarning(
            "Authorization code {CodeId} was presented again; ended session {SessionId}, revoking {Count} token(s)",
            entity.Id,
            token.SessionId,
            revoked
        );
    }

    private RedeemOAuthAuthorizationCodeResult Refused(
        RedeemOAuthAuthorizationCodeResultCode resultCode,
        Guid? codeId
    )
    {
        _logger.LogInformation(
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
