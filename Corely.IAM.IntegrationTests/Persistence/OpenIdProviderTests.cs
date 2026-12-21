using System.IdentityModel.Tokens.Jwt;
using Corely.IAM.Audits.Entities;
using Corely.IAM.IntegrationTests.Infrastructure;
using Corely.IAM.Models;
using Corely.IAM.OAuthAuthorizationCodes.Entities;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Platform.Models;
using Corely.IAM.Platform.Providers;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Corely.IAM.IntegrationTests.Persistence;

public class OpenIdProviderTests : IAsyncLifetime
{
    private const string CLIENT_ID = "app";
    private const string REDIRECT_URI = "com.example.app:/callback";
    private const string VERIFIER = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
    private const string CHALLENGE = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";
    private const string ISSUER = "https://auth.example.com";

    private readonly IamScenario _scenario = new();

    public ValueTask InitializeAsync() => _scenario.InitializeAsync();

    public ValueTask DisposeAsync() => _scenario.DisposeAsync();

    private Task<string> IssueCodeAsync(params string[] scopes) =>
        IssueCodeAsync(_scenario.DirectMemberUsername, CLIENT_ID, scopes);

    private Task<string> IssueCodeAsync(string username, string clientId, params string[] scopes) =>
        _scenario.ActAsAsync(
            username,
            _scenario.AccountId,
            async services =>
            {
                var result = await services
                    .GetRequiredService<IOpenIdProviderService>()
                    .IssueOAuthAuthorizationCodeAsync(
                        new IssueOAuthAuthorizationCodeRequest(
                            clientId,
                            REDIRECT_URI,
                            CHALLENGE,
                            scopes,
                            "nonce"
                        )
                    );
                Assert.Equal(IssueOAuthAuthorizationCodeResultCode.Success, result.ResultCode);
                return result.Code!;
            }
        );

    private Task<RedeemOAuthAuthorizationCodeResult> RedeemAsync(
        string code,
        string clientId = CLIENT_ID,
        string? deviceId = null
    ) =>
        _scenario.Host.WithScopeAsync(services =>
            services
                .GetRequiredService<IOpenIdProviderService>()
                .RedeemOAuthAuthorizationCodeAsync(
                    new RedeemOAuthAuthorizationCodeRequest(
                        code,
                        clientId,
                        REDIRECT_URI,
                        VERIFIER,
                        ISSUER,
                        deviceId
                    )
                )
        );

    private async Task<AuthTokenEntity> SignInOnDeviceAsync(
        string username,
        string clientId,
        string deviceId
    )
    {
        var redeemed = await RedeemAsync(
            await IssueCodeAsync(username, clientId),
            clientId,
            deviceId
        );
        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.Success, redeemed.ResultCode);
        var tokenId = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(redeemed.AuthToken).Id);
        return await TokenAsync(tokenId);
    }

    private Task<AuthTokenEntity> TokenAsync(Guid tokenId) =>
        _scenario.Host.QueryAsync(db =>
            db.AuthTokens.AsNoTracking().SingleAsync(t => t.Id == tokenId)
        );

    [Fact]
    public async Task ADevice_KeepsOneSession_PerUserAndClient()
    {
        var first = await SignInOnDeviceAsync(_scenario.DirectMemberUsername, CLIENT_ID, "phone-1");
        var otherClient = await SignInOnDeviceAsync(
            _scenario.DirectMemberUsername,
            "other-app",
            "phone-1"
        );
        var otherUser = await SignInOnDeviceAsync(_scenario.OwnerUsername, CLIENT_ID, "phone-1");

        var second = await SignInOnDeviceAsync(
            _scenario.DirectMemberUsername,
            CLIENT_ID,
            "phone-1"
        );

        Assert.NotNull((await TokenAsync(first.Id)).RevokedUtc);
        Assert.Null((await TokenAsync(otherClient.Id)).RevokedUtc);
        Assert.Null((await TokenAsync(otherUser.Id)).RevokedUtc);
        Assert.Null(second.RevokedUtc);
        Assert.Equal(first.DeviceId, second.DeviceId);
        var revocation = await _scenario.Host.QueryAsync(db =>
            db.Set<AuditEntryEntity>()
                .AsNoTracking()
                .SingleAsync(e =>
                    e.Operation
                    == OpenIdProviderServiceAuditDecorator.REVOKE_REPLACED_DEVICE_SESSIONS_OPERATION
                )
        );
        Assert.Equal(_scenario.DirectMemberUserId, revocation.ActorUserId);
        Assert.Equal(AuthAction.Update, revocation.Action);
    }

    [Fact]
    public async Task ADevicesSession_KeepsItsDeviceId_WhenRenewed()
    {
        var redeemed = await RedeemAsync(await IssueCodeAsync(), deviceId: "phone-1");

        _scenario.Host.TimeProvider.AdvanceSeconds(60);
        var renewed = await _scenario.Host.WithScopeAsync(services =>
            services
                .GetRequiredService<IAuthenticationService>()
                .RenewAuthTokenAsync(new RenewAuthTokenRequest(redeemed.RefreshToken!, CLIENT_ID))
        );

        Assert.Equal(RenewAuthTokenResultCode.Success, renewed.ResultCode);
        Assert.Equal(
            $"oauth:{CLIENT_ID}:phone-1",
            (await TokenAsync(renewed.AuthTokenId!.Value)).DeviceId
        );
    }

    private Task<int> CodeCountAsync() =>
        _scenario.Host.QueryAsync(db => db.Set<OAuthAuthorizationCodeEntity>().CountAsync());

    [Fact]
    public async Task ACode_IsRedeemedOnce_ByTheConditionalClaim()
    {
        var code = await IssueCodeAsync("openid");

        var first = await RedeemAsync(code);
        var second = await RedeemAsync(code);

        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.Success, first.ResultCode);
        Assert.NotNull(first.IdToken);
        Assert.Equal(
            RedeemOAuthAuthorizationCodeResultCode.CodeAlreadyRedeemedError,
            second.ResultCode
        );
        var row = await _scenario.Host.QueryAsync(db =>
            db.Set<OAuthAuthorizationCodeEntity>().AsNoTracking().SingleAsync()
        );
        Assert.NotNull(row.RedeemedUtc);
        Assert.NotNull(row.AuthTokenId);
    }

    [Fact]
    public async Task TheSessionACodeStarts_IsANativeSession_AndRenews()
    {
        var redeemed = await RedeemAsync(await IssueCodeAsync());

        var session = await _scenario.Host.QueryAsync(db =>
            db.AuthTokens.AsNoTracking()
                .SingleAsync(t => t.OAuthClientId == CLIENT_ID && t.RevokedUtc == null)
        );
        Assert.Equal(_scenario.AccountId, session.AccountId);

        _scenario.Host.TimeProvider.AdvanceSeconds(60);
        var renewed = await _scenario.Host.WithScopeAsync(services =>
            services
                .GetRequiredService<IAuthenticationService>()
                .RenewAuthTokenAsync(new RenewAuthTokenRequest(redeemed.RefreshToken!))
        );
        Assert.Equal(RenewAuthTokenResultCode.Success, renewed.ResultCode);
        var renewedRow = await _scenario.Host.QueryAsync(db =>
            db.AuthTokens.AsNoTracking().SingleAsync(t => t.Id == renewed.AuthTokenId)
        );
        Assert.Equal(CLIENT_ID, renewedRow.OAuthClientId);
    }

    [Fact]
    public async Task ACode_IsDeletedWithItsUser()
    {
        await IssueCodeAsync();

        var deleted = await _scenario.ActAsAsync(
            _scenario.DirectMemberUsername,
            null,
            services => services.GetRequiredService<IDeregistrationService>().DeregisterUserAsync()
        );

        Assert.Equal(DeregisterUserResultCode.Success, deleted.ResultCode);
        Assert.Equal(0, await CodeCountAsync());
    }

    [Fact]
    public async Task ACode_IsDeletedWithItsAccount()
    {
        await IssueCodeAsync();

        var access = await _scenario.ActAsAsync(
            _scenario.OwnerUsername,
            _scenario.AccountId,
            services =>
                services
                    .GetRequiredService<IDeregistrationService>()
                    .DeregisterAccountAccessAsync(
                        new DeregisterAccountAccessRequest(_scenario.AccountId)
                    )
        );
        var deleted = await _scenario.AsSystemAsync(services =>
            services
                .GetRequiredService<IDeregistrationService>()
                .DeregisterAccountAsync(new DeregisterAccountRequest(_scenario.AccountId))
        );

        Assert.Equal(DeregisterAccountAccessResultCode.Success, access.ResultCode);
        Assert.Equal(DeregisterAccountResultCode.Success, deleted.ResultCode);
        Assert.Equal(0, await CodeCountAsync());
    }

    [Fact]
    public async Task ExpiredCodes_AreDeleted_WithExpiredTokens()
    {
        await IssueCodeAsync();
        _scenario.Host.TimeProvider.AdvanceSeconds(OAuthAuthorizationCodeEntity.CODE_TTL_SECONDS);

        var result = await _scenario.AsSystemAsync(services =>
            services.GetRequiredService<IAuthenticationService>().DeleteExpiredAuthTokensAsync()
        );

        Assert.Equal(DeleteExpiredAuthTokensResultCode.Success, result.ResultCode);
        Assert.Equal(0, await CodeCountAsync());
    }

    [Fact]
    public async Task SessionColumns_HoldTheirLongestValues()
    {
        var device = new SessionDevice
        {
            Browser = new string('b', SessionDevice.FIELD_MAX_LENGTH),
            OperatingSystem = new string('o', SessionDevice.FIELD_MAX_LENGTH),
            Type = SessionDeviceType.Tablet,
        };
        var ipAddress = "ffff:ffff:ffff:ffff:ffff:ffff:255.255.255.255";
        var tokenId = Guid.CreateVersion7();

        await _scenario.Host.QueryAsync(db =>
        {
            db.AuthTokens.Add(
                new AuthTokenEntity
                {
                    Id = tokenId,
                    UserId = _scenario.DirectMemberUserId,
                    DeviceId = "d",
                    SessionId = Guid.CreateVersion7(),
                    RefreshSecretHash = "h",
                    OAuthClientId = new string(
                        'c',
                        IssueOAuthAuthorizationCodeRequest.CLIENT_ID_MAX_LENGTH
                    ),
                    Device = device.ToStoredValue(),
                    IpAddress = ipAddress,
                }
            );
            return db.SaveChangesAsync();
        });

        var stored = await _scenario.Host.QueryAsync(db =>
            db.AuthTokens.AsNoTracking().SingleAsync(t => t.Id == tokenId)
        );
        Assert.Equal(device, SessionDevice.FromStoredValue(stored.Device));
        Assert.Equal(ipAddress, stored.IpAddress);
        Assert.Equal(AuthTokenEntity.IP_ADDRESS_MAX_LENGTH, ipAddress.Length);
    }

    [Fact]
    public async Task IssuerKeyVersions_AreUnique()
    {
        IssuerAsymmetricKeyEntity Key() =>
            new()
            {
                Id = Guid.CreateVersion7(),
                KeyUsedFor = KeyUsedFor.Signature,
                ProviderName = "p",
                Version = 1,
                PublicKey = "pub",
                EncryptedPrivateKey = "priv",
            };
        await _scenario.Host.QueryAsync(db =>
        {
            db.Set<IssuerAsymmetricKeyEntity>().Add(Key());
            return db.SaveChangesAsync();
        });

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            _scenario.Host.QueryAsync(db =>
            {
                db.Set<IssuerAsymmetricKeyEntity>().Add(Key());
                return db.SaveChangesAsync();
            })
        );
    }

    [Fact]
    public async Task TheIssuerKey_IsCreatedOnce_AndPublished()
    {
        var first = await _scenario.Host.WithScopeAsync(services =>
            services.GetRequiredService<IOpenIdProviderService>().GetIssuerJsonWebKeySetAsync()
        );
        var second = await _scenario.Host.WithScopeAsync(services =>
            services.GetRequiredService<IOpenIdProviderService>().GetIssuerJsonWebKeySetAsync()
        );

        Assert.Equal(AccountJsonWebKey.IssuerKeyIdFor(1), Assert.Single(first.Keys).KeyId);
        Assert.Equal(first.Keys.Single().Modulus, Assert.Single(second.Keys).Modulus);
        Assert.Equal(
            1,
            await _scenario.Host.QueryAsync(db => db.Set<IssuerAsymmetricKeyEntity>().CountAsync())
        );
    }

    [Fact]
    public async Task TheNewSecuritySettings_RoundTrip()
    {
        await _scenario.Host.WithScopeAsync(async services =>
        {
            var result = await services
                .GetRequiredService<IPlatformService>()
                .BootstrapPlatformAsync(
                    new BootstrapPlatformRequest("Platform", "platform-owner", "po@example.com")
                );
            Assert.Equal(BootstrapPlatformResultCode.Success, result.ResultCode);
        });
        var changed = SecurityPolicy.Default with
        {
            NativeSessionTtlSeconds = 31536000,
            NativeSessionIdleTimeoutSeconds = 86400,
            RecordSessionIpAddress = false,
        };

        var saved = await _scenario.AsSystemAsync(services =>
            services.GetRequiredService<IPlatformService>().UpdateSecuritySettingsAsync(changed)
        );
        _scenario.Host.TimeProvider.AdvanceSeconds(3600);
        var inForce = await _scenario.Host.WithScopeAsync(services =>
            services.GetRequiredService<ISecurityPolicyProvider>().GetPolicyAsync()
        );

        Assert.Equal(ModifyResultCode.Success, saved.ResultCode);
        Assert.Equal(31536000, inForce.NativeSessionTtlSeconds);
        Assert.Equal(86400, inForce.NativeSessionIdleTimeoutSeconds);
        Assert.False(inForce.RecordSessionIpAddress);
    }
}
