using System.IdentityModel.Tokens.Jwt;
using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.OAuthAuthorizationCodes.Entities;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Entities;
using Corely.IAM.Validators;
using Corely.Security.Hashing.Factories;
using Corely.Security.Secrets;
using Corely.Security.Signature;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Corely.IAM.UnitTests.Security.Providers;

public class SessionTokenProviderTests
{
    private readonly ServiceFactory _serviceFactory = new();
    private readonly Mock<IRequestOriginProvider> _origin = new();
    private readonly DateTime _now = DateTime.UtcNow;

    private SessionTokenProvider CreateProvider(SecurityPolicy? policy = null) =>
        new(
            _serviceFactory.GetRequiredService<IRepo<AuthTokenEntity>>(),
            _serviceFactory.GetRequiredService<IRepo<OAuthAuthorizationCodeEntity>>(),
            _serviceFactory.GetRequiredService<ISecurityProvider>(),
            new FixedSecurityPolicyProvider(policy ?? SecurityPolicy.Default),
            _serviceFactory.GetRequiredService<IHashProviderFactory>(),
            _serviceFactory.GetRequiredService<IamHashCodes>(),
            _serviceFactory.GetRequiredService<ISecretProvider>(),
            _origin.Object,
            _serviceFactory.GetRequiredService<IValidationProvider>(),
            _serviceFactory.GetRequiredService<ILogger<SessionTokenProvider>>(),
            TimeProvider.System
        );

    private SessionTokenSubject Subject(
        string? clientId = null,
        SessionDevice? device = null,
        string? signatureProvider = null
    )
    {
        var security = _serviceFactory.GetRequiredService<ISecurityProvider>();
        var key = signatureProvider is null
            ? security.GetAsymmetricSignatureKeyEncryptedWithSystemKey()
            : security.GetAsymmetricSignatureKeyEncryptedWithSystemKey(signatureProvider);
        return new SessionTokenSubject(
            TokenPrincipalType.User,
            Guid.CreateVersion7(),
            new UserAsymmetricKeyEntity
            {
                KeyUsedFor = KeyUsedFor.Signature,
                ProviderName = key.ProviderName,
                PublicKey = key.PublicKey,
                EncryptedPrivateKey = key.PrivateKey.Secret,
            },
            "device",
            [],
            null,
            OAuthClientId: clientId,
            Device: device
        );
    }

    private async Task<AuthTokenEntity> StoredAsync(IssuedSessionToken issued) =>
        (
            await _serviceFactory
                .GetRequiredService<IRepo<AuthTokenEntity>>()
                .GetAsync(t => t.Id == issued.TokenId)
        )!;

    private void Origin(SessionDevice? device, string? ipAddress) =>
        _origin.Setup(o => o.GetRequestOrigin()).Returns(new RequestOrigin(device, ipAddress));

    [Fact]
    public async Task Issue_StoresTheDeviceAndAddress_ForANewSession()
    {
        Origin(
            new SessionDevice { Browser = "Chrome", OperatingSystem = "Windows" },
            "203.0.113.7"
        );

        var stored = await StoredAsync(
            await CreateProvider()
                .IssueAsync(Subject(), Guid.CreateVersion7(), Guid.CreateVersion7(), _now)
        );

        Assert.Equal("Chrome", SessionDevice.FromStoredValue(stored.Device)!.Browser);
        Assert.Equal("203.0.113.7", stored.IpAddress);
        Assert.Null(stored.OAuthClientId);
    }

    [Fact]
    public async Task IsSignedBy_RefusesTheSameKey_UnderAnAlgorithmIamDoesNotIssue()
    {
        Origin(null, null);
        var subject = Subject(signatureProvider: AsymmetricSignatureConstants.RSA_SHA256_CODE);
        var provider = CreateProvider();
        var issued = await provider.IssueAsync(
            subject,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            _now
        );
        var security = _serviceFactory.GetRequiredService<ISecurityProvider>();
        var privateKey = security
            .GetAsymmetricSigningCredentials(
                subject.SignatureKey.ProviderName,
                security.DecryptWithSystemKey(subject.SignatureKey.EncryptedPrivateKey),
                true
            )
            .Key;
        var handler = new JwtSecurityTokenHandler();
        var resigned = handler.WriteToken(
            new JwtSecurityToken(
                new JwtHeader(new SigningCredentials(privateKey, SecurityAlgorithms.RsaSha512)),
                handler.ReadJwtToken(issued.Token).Payload
            )
        );

        Assert.True(provider.IsSignedBy(issued.Token, [subject.SignatureKey]));
        Assert.False(provider.IsSignedBy(resigned, [subject.SignatureKey]));
    }

    [Fact]
    public async Task Issue_PrefersTheSubjectsDevice_OverTheRequestsOne()
    {
        Origin(new SessionDevice { Browser = "okhttp" }, null);

        var stored = await StoredAsync(
            await CreateProvider()
                .IssueAsync(
                    Subject(device: new SessionDevice { Browser = "Safari" }),
                    Guid.CreateVersion7(),
                    Guid.CreateVersion7(),
                    _now
                )
        );

        Assert.Equal("Safari", SessionDevice.FromStoredValue(stored.Device)!.Browser);
    }

    [Fact]
    public async Task Issue_CarriesTheDeviceAndApp_FromTheRowItReplaces_WithAFreshAddress()
    {
        Origin(new SessionDevice { Browser = "okhttp" }, "198.51.100.9");
        var replaced = new AuthTokenEntity
        {
            Device = new SessionDevice { Browser = "Safari" }.ToStoredValue(),
            OAuthClientId = "app",
            IpAddress = "203.0.113.7",
        };

        var issued = await CreateProvider()
            .IssueAsync(Subject(), Guid.CreateVersion7(), Guid.CreateVersion7(), _now, replaced);
        var stored = await StoredAsync(issued);

        Assert.Equal("Safari", SessionDevice.FromStoredValue(stored.Device)!.Browser);
        Assert.Equal("app", stored.OAuthClientId);
        Assert.Equal("198.51.100.9", stored.IpAddress);
        Assert.Equal(
            "app",
            new JwtSecurityTokenHandler()
                .ReadJwtToken(issued.Token)
                .Claims.Single(c => c.Type == SessionTokenProvider.CLIENT_ID_CLAIM)
                .Value
        );
    }

    [Fact]
    public async Task Issue_KeepsTheLastAddress_WhenTheRequestHasNone()
    {
        Origin(null, null);
        var replaced = new AuthTokenEntity { IpAddress = "203.0.113.7" };

        var stored = await StoredAsync(
            await CreateProvider()
                .IssueAsync(Subject(), Guid.CreateVersion7(), Guid.CreateVersion7(), _now, replaced)
        );

        Assert.Equal("203.0.113.7", stored.IpAddress);
    }

    [Fact]
    public async Task Issue_StoresNoAddress_WhenTheSettingIsOff()
    {
        Origin(null, "203.0.113.7");

        var stored = await StoredAsync(
            await CreateProvider(SecurityPolicy.Default with { RecordSessionIpAddress = false })
                .IssueAsync(Subject(), Guid.CreateVersion7(), Guid.CreateVersion7(), _now)
        );

        Assert.Null(stored.IpAddress);
    }

    [Fact]
    public async Task Issue_StoresNoDevice_WhenItFailsValidation()
    {
        Origin(
            new SessionDevice { Browser = new string('b', SessionDevice.FIELD_MAX_LENGTH + 1) },
            null
        );

        var stored = await StoredAsync(
            await CreateProvider()
                .IssueAsync(Subject(), Guid.CreateVersion7(), Guid.CreateVersion7(), _now)
        );

        Assert.Null(stored.Device);
    }

    [Fact]
    public async Task Issue_RefusesAnAddressLongerThanTheColumn()
    {
        Origin(null, new string('1', AuthTokenEntity.IP_ADDRESS_MAX_LENGTH + 1));

        var stored = await StoredAsync(
            await CreateProvider()
                .IssueAsync(Subject(), Guid.CreateVersion7(), Guid.CreateVersion7(), _now)
        );

        Assert.Null(stored.IpAddress);
    }

    [Fact]
    public async Task Issue_GivesAnAppSessionTheNativeLifetime()
    {
        Origin(null, null);
        var policy = SecurityPolicy.Default with
        {
            AuthSessionIdleTimeoutSeconds = 3600,
            NativeSessionIdleTimeoutSeconds = 864000,
        };
        var provider = CreateProvider(policy);

        var browser = await provider.IssueAsync(
            Subject(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            _now
        );
        var app = await provider.IssueAsync(
            Subject(clientId: "app"),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            _now
        );

        Assert.True(browser.RefreshExpiresUtc <= DateTime.UtcNow.AddSeconds(3600));
        Assert.True(app.RefreshExpiresUtc > DateTime.UtcNow.AddSeconds(800000));
    }

    [Fact]
    public async Task ReadClaims_ReadsTheClientId()
    {
        Origin(null, null);
        var issued = await CreateProvider()
            .IssueAsync(
                Subject(clientId: "app"),
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                _now
            );

        var claims = CreateProvider().ReadClaims(issued.Token, out _);

        Assert.Equal("app", claims!.OAuthClientId);
    }

    [Fact]
    public async Task DeleteExpired_RemovesExpiredCodes()
    {
        var codes = _serviceFactory.GetRequiredService<IRepo<OAuthAuthorizationCodeEntity>>();
        await codes.CreateAsync(
            new OAuthAuthorizationCodeEntity
            {
                Id = Guid.CreateVersion7(),
                ExpiresUtc = DateTime.UtcNow.AddSeconds(-1),
            }
        );
        var live = await codes.CreateAsync(
            new OAuthAuthorizationCodeEntity
            {
                Id = Guid.CreateVersion7(),
                ExpiresUtc = DateTime.UtcNow.AddMinutes(1),
            }
        );

        await CreateProvider().DeleteExpiredAsync();

        Assert.Equal([live.Id], (await codes.ListAsync(_ => true)).Select(c => c.Id));
    }
}
