using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Corely.Common.Extensions;
using Corely.IAM.Extensions;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Processors;

namespace Corely.IAM.Security.Providers;

internal class IdTokenProvider(
    IIssuerKeyProcessor issuerKeyProcessor,
    ISecurityProvider securityProvider,
    TimeProvider timeProvider
) : IIdTokenProvider
{
    public const string AUTH_TIME_CLAIM = "auth_time";
    public const string NONCE_CLAIM = "nonce";
    public const string PREFERRED_USERNAME_CLAIM = "preferred_username";
    public const string EMAIL_CLAIM = "email";
    public const string EMAIL_VERIFIED_CLAIM = "email_verified";

    private readonly IIssuerKeyProcessor _issuerKeyProcessor = issuerKeyProcessor.ThrowIfNull(
        nameof(issuerKeyProcessor)
    );
    private readonly ISecurityProvider _securityProvider = securityProvider.ThrowIfNull(
        nameof(securityProvider)
    );
    private readonly TimeProvider _timeProvider = timeProvider.ThrowIfNull(nameof(timeProvider));

    public async Task<string> WriteAsync(IdTokenSubject subject)
    {
        var key = await _issuerKeyProcessor.GetSigningKeyAsync();
        var credentials = _securityProvider.GetAsymmetricSigningCredentials(
            key.ProviderName,
            _securityProvider.DecryptWithSystemKey(key.EncryptedPrivateKey),
            true
        );
        credentials.Key.KeyId = AccountJsonWebKey.IssuerKeyIdFor(key.Version);

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Sub, subject.User.Id.ToString()),
            new(JwtRegisteredClaimNames.Iat, now.UnixSecondsText(), ClaimValueTypes.Integer64),
            new(
                AUTH_TIME_CLAIM,
                subject.AuthenticatedUtc.UnixSecondsText(),
                ClaimValueTypes.Integer64
            ),
        ];
        if (!string.IsNullOrWhiteSpace(subject.Nonce))
            claims.Add(new Claim(NONCE_CLAIM, subject.Nonce));
        if (subject.Scopes.Contains(IssueOAuthAuthorizationCodeRequest.PROFILE_SCOPE))
            claims.Add(new Claim(PREFERRED_USERNAME_CLAIM, subject.User.Username));
        if (subject.Scopes.Contains(IssueOAuthAuthorizationCodeRequest.EMAIL_SCOPE))
        {
            claims.Add(new Claim(EMAIL_CLAIM, subject.User.Email));
            claims.Add(
                new Claim(
                    EMAIL_VERIFIED_CLAIM,
                    subject.User.EmailVerifiedUtc is not null ? "true" : "false",
                    ClaimValueTypes.Boolean
                )
            );
        }

        var token = new JwtSecurityToken(
            issuer: subject.Issuer,
            audience: subject.Audience,
            claims: claims,
            notBefore: null,
            expires: subject.ExpiresUtc,
            signingCredentials: credentials
        );
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
