using System.IdentityModel.Tokens.Jwt;
using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Accounts.Entities;
using Corely.IAM.Accounts.Models;
using Corely.IAM.OAuthAuthorizationCodes.Entities;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.OAuthAuthorizationCodes.Processors;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Providers;
using Corely.IAM.Validators;
using Corely.Security.Hashing.Factories;
using Corely.Security.Secrets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.OAuthAuthorizationCodes.Processors;

public class OAuthAuthorizationCodeProcessorTests
{
    private const string CLIENT_ID = "app";
    private const string REDIRECT_URI = "com.example.app:/callback";
    private const string VERIFIER = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
    private const string CHALLENGE = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";
    private const string ISSUER = "https://auth.example.com";

    private readonly ControllableTimeProvider _time = new(
        new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc)
    );
    private readonly Mock<IRequestOriginProvider> _origin = new();
    private readonly ServiceFactory _serviceFactory;
    private readonly OAuthAuthorizationCodeProcessor _processor;

    public OAuthAuthorizationCodeProcessorTests()
    {
        _origin.Setup(o => o.GetRequestOrigin()).Returns(RequestOrigin.None);
        _serviceFactory = new(services =>
        {
            services.AddSingleton<TimeProvider>(_time);
            services.AddSingleton(_origin.Object);
        });
        _processor = new(
            _serviceFactory.GetRequiredService<IRepo<OAuthAuthorizationCodeEntity>>(),
            _serviceFactory.GetRequiredService<IReadonlyRepo<AuthTokenEntity>>(),
            _serviceFactory.GetRequiredService<IAuthenticationProvider>(),
            _serviceFactory.GetRequiredService<ISessionTokenProvider>(),
            _serviceFactory.GetRequiredService<IIdTokenProvider>(),
            _serviceFactory.GetRequiredService<IUserContextProvider>(),
            _origin.Object,
            _serviceFactory.GetRequiredService<IValidationProvider>(),
            _serviceFactory.GetRequiredService<IHashProviderFactory>(),
            _serviceFactory.GetRequiredService<IamHashCodes>(),
            _serviceFactory.GetRequiredService<ISecretProvider>(),
            _time,
            _serviceFactory.GetRequiredService<ILogger<OAuthAuthorizationCodeProcessor>>()
        );
    }

    private static IssueOAuthAuthorizationCodeRequest IssueRequest(params string[] scopes) =>
        new(CLIENT_ID, REDIRECT_URI, CHALLENGE, scopes, "nonce-1");

    private static RedeemOAuthAuthorizationCodeRequest RedeemRequest(string code) =>
        new(code, CLIENT_ID, REDIRECT_URI, VERIFIER, ISSUER);

    private async Task<(UserEntity User, AccountEntity Account)> SignInAsync(
        bool withAccount = true,
        Guid? authTokenId = null,
        string username = "alice"
    )
    {
        var account = await _serviceFactory
            .GetRequiredService<IRepo<AccountEntity>>()
            .CreateAsync(
                new AccountEntity
                {
                    Id = Guid.CreateVersion7(),
                    AccountName = "acme",
                    Users = [],
                }
            );
        var signatureKey = _serviceFactory
            .GetRequiredService<ISecurityProvider>()
            .GetAsymmetricSignatureKeyEncryptedWithSystemKey();
        var user = await _serviceFactory
            .GetRequiredService<IRepo<UserEntity>>()
            .CreateAsync(
                new UserEntity
                {
                    Id = Guid.CreateVersion7(),
                    Username = username,
                    Email = $"{username}@example.com",
                    EmailVerifiedUtc = _time.GetUtcNow().UtcDateTime,
                    SymmetricKeys = [],
                    AsymmetricKeys =
                    [
                        new UserAsymmetricKeyEntity
                        {
                            KeyUsedFor = KeyUsedFor.Signature,
                            ProviderName = signatureKey.ProviderName,
                            PublicKey = signatureKey.PublicKey,
                            EncryptedPrivateKey = signatureKey.PrivateKey.Secret,
                        },
                    ],
                    Accounts = [account],
                    Groups = [],
                    Roles = [],
                }
            );

        _serviceFactory
            .GetRequiredService<IUserContextSetter>()
            .SetUserContext(
                new UserContext(
                    new User
                    {
                        Id = user.Id,
                        Username = user.Username,
                        Email = user.Email,
                    },
                    withAccount
                        ? new Account { Id = account.Id, AccountName = account.AccountName }
                        : null,
                    "browser-device",
                    [new Account { Id = account.Id, AccountName = account.AccountName }],
                    authTokenId
                )
            );
        return (user, account);
    }

    private async Task<string> IssueCodeAsync(params string[] scopes)
    {
        var result = await _processor.IssueAsync(IssueRequest(scopes));
        Assert.Equal(IssueOAuthAuthorizationCodeResultCode.Success, result.ResultCode);
        return result.Code!;
    }

    private async Task<OAuthAuthorizationCodeEntity> StoredCodeAsync(string code)
    {
        OAuthAuthorizationCode.TryParse(code, out var parsed);
        return (
            await _serviceFactory
                .GetRequiredService<IRepo<OAuthAuthorizationCodeEntity>>()
                .GetAsync(c => c.Id == parsed.Id)
        )!;
    }

    [Fact]
    public async Task Issue_StoresAHashOfTheCode_WithEveryBinding()
    {
        var (user, account) = await SignInAsync();

        var code = await IssueCodeAsync("openid", "email");
        var stored = await StoredCodeAsync(code);

        Assert.DoesNotContain(code.Split('.')[1], stored.CodeHash);
        Assert.Equal(user.Id, stored.UserId);
        Assert.Equal(account.Id, stored.AccountId);
        Assert.Equal(CLIENT_ID, stored.OAuthClientId);
        Assert.Equal(REDIRECT_URI, stored.RedirectUri);
        Assert.Equal(CHALLENGE, stored.CodeChallenge);
        Assert.Equal("openid email", stored.Scope);
        Assert.Equal("nonce-1", stored.Nonce);
        Assert.Equal(
            _time.GetUtcNow().UtcDateTime.AddSeconds(OAuthAuthorizationCodeEntity.CODE_TTL_SECONDS),
            stored.ExpiresUtc
        );
    }

    [Fact]
    public async Task Issue_TakesTheAuthenticationTime_FromTheBrowserSession()
    {
        var started = _time.GetUtcNow().UtcDateTime.AddHours(-2);
        var tokenId = Guid.CreateVersion7();
        await _serviceFactory
            .GetRequiredService<IRepo<AuthTokenEntity>>()
            .CreateAsync(
                new AuthTokenEntity
                {
                    Id = tokenId,
                    DeviceId = "browser-device",
                    SessionId = Guid.CreateVersion7(),
                    SessionStartedUtc = started,
                    RefreshSecretHash = "hash",
                }
            );
        await SignInAsync(authTokenId: tokenId);

        var stored = await StoredCodeAsync(await IssueCodeAsync());

        Assert.Equal(started, stored.AuthenticatedUtc);
    }

    [Fact]
    public async Task Issue_StoresTheDeviceTheBrowserReports()
    {
        await SignInAsync();
        _origin
            .Setup(o => o.GetRequestOrigin())
            .Returns(
                new RequestOrigin(
                    new SessionDevice
                    {
                        Browser = "Safari",
                        OperatingSystem = "iOS",
                        Type = SessionDeviceType.Mobile,
                    },
                    "203.0.113.7"
                )
            );

        var stored = await StoredCodeAsync(await IssueCodeAsync());

        Assert.Equal("Safari", SessionDevice.FromStoredValue(stored.Device)!.Browser);
    }

    [Fact]
    public async Task Issue_RefusesWithoutACurrentAccount()
    {
        await SignInAsync(withAccount: false);

        var result = await _processor.IssueAsync(IssueRequest());

        Assert.Equal(IssueOAuthAuthorizationCodeResultCode.NoAccountError, result.ResultCode);
        Assert.Null(result.Code);
    }

    [Fact]
    public async Task Issue_RefusesWithoutAUser()
    {
        var result = await _processor.IssueAsync(IssueRequest());

        Assert.Equal(IssueOAuthAuthorizationCodeResultCode.UnauthorizedError, result.ResultCode);
    }

    [Fact]
    public async Task Issue_RefusesAnInvalidRequest()
    {
        await SignInAsync();

        var result = await _processor.IssueAsync(IssueRequest("documents.read"));

        Assert.Equal(IssueOAuthAuthorizationCodeResultCode.ValidationError, result.ResultCode);
    }

    [Fact]
    public async Task Redeem_StartsANativeSession_WithAnIdToken()
    {
        var (user, account) = await SignInAsync();
        var code = await IssueCodeAsync("openid", "profile", "email");

        var result = await _processor.RedeemAsync(RedeemRequest(code));

        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.Success, result.ResultCode);
        Assert.NotNull(result.AuthToken);
        Assert.NotNull(result.RefreshToken);
        Assert.Equal(["openid", "profile", "email"], result.Scopes);

        var accessToken = new JwtSecurityTokenHandler().ReadJwtToken(result.AuthToken);
        Assert.Equal(CLIENT_ID, accessToken.Claims.Single(c => c.Type == "client_id").Value);
        Assert.Equal(
            account.Id.ToString(),
            accessToken
                .Claims.Single(c => c.Type == SessionTokenProvider.SIGNED_IN_ACCOUNT_ID_CLAIM)
                .Value
        );

        var idToken = new JwtSecurityTokenHandler().ReadJwtToken(result.IdToken);
        Assert.Equal(ISSUER, idToken.Issuer);
        Assert.Equal(CLIENT_ID, idToken.Audiences.Single());
        Assert.Equal(user.Id.ToString(), idToken.Subject);
        Assert.Equal("nonce-1", idToken.Claims.Single(c => c.Type == "nonce").Value);
        Assert.Equal(accessToken.ValidTo, idToken.ValidTo);
    }

    [Fact]
    public async Task Redeem_GivesTheSessionItsAppAndItsOwnDevice()
    {
        await SignInAsync();
        _origin
            .Setup(o => o.GetRequestOrigin())
            .Returns(
                new RequestOrigin(
                    new SessionDevice { Browser = "Safari", OperatingSystem = "iOS" },
                    null
                )
            );
        var code = await IssueCodeAsync();
        _origin
            .Setup(o => o.GetRequestOrigin())
            .Returns(new RequestOrigin(new SessionDevice { Browser = "okhttp" }, "198.51.100.4"));

        var result = await _processor.RedeemAsync(RedeemRequest(code));

        var tokenId = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(result.AuthToken).Id);
        var session = await _serviceFactory
            .GetRequiredService<IRepo<AuthTokenEntity>>()
            .GetAsync(t => t.Id == tokenId);
        Assert.Equal(CLIENT_ID, session!.OAuthClientId);
        Assert.NotEqual("browser-device", session.DeviceId);
        Assert.Equal("Safari", SessionDevice.FromStoredValue(session.Device)!.Browser);
        Assert.Equal("198.51.100.4", session.IpAddress);
    }

    private async Task<AuthTokenEntity> SessionOfAsync(RedeemOAuthAuthorizationCodeResult result)
    {
        var tokenId = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(result.AuthToken).Id);
        return (
            await _serviceFactory
                .GetRequiredService<IRepo<AuthTokenEntity>>()
                .GetAsync(t => t.Id == tokenId)
        )!;
    }

    private async Task<RedeemOAuthAuthorizationCodeResult> SignInOnDeviceAsync(
        string? deviceId,
        string clientId = CLIENT_ID
    )
    {
        var issued = await _processor.IssueAsync(IssueRequest() with { OAuthClientId = clientId });
        var result = await _processor.RedeemAsync(
            RedeemRequest(issued.Code!) with
            {
                OAuthClientId = clientId,
                DeviceId = deviceId,
            }
        );
        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.Success, result.ResultCode);
        return result;
    }

    private async Task EnterAnotherAccountAsync(UserEntity user)
    {
        var account = await _serviceFactory
            .GetRequiredService<IRepo<AccountEntity>>()
            .CreateAsync(
                new AccountEntity
                {
                    Id = Guid.CreateVersion7(),
                    AccountName = "globex",
                    Users = [],
                }
            );
        var userRepo = _serviceFactory.GetRequiredService<IRepo<UserEntity>>();
        var stored = await userRepo.GetAsync(
            u => u.Id == user.Id,
            include: q => q.Include(u => u.Accounts)
        );
        stored!.Accounts!.Add(account);
        await userRepo.UpdateAsync(stored);
        _serviceFactory
            .GetRequiredService<IUserContextSetter>()
            .SetUserContext(
                new UserContext(
                    new User
                    {
                        Id = user.Id,
                        Username = user.Username,
                        Email = user.Email,
                    },
                    new Account { Id = account.Id, AccountName = account.AccountName },
                    "browser-device",
                    [new Account { Id = account.Id, AccountName = account.AccountName }],
                    null
                )
            );
    }

    [Fact]
    public async Task Redeem_WithADeviceId_KeepsItScopedToTheClient()
    {
        await SignInAsync();

        var session = await SessionOfAsync(await SignInOnDeviceAsync("phone-1"));

        Assert.Equal($"oauth:{CLIENT_ID}:phone-1", session.DeviceId);
    }

    [Fact]
    public async Task Redeem_OnTheSameDevice_RevokesTheEarlierSession()
    {
        await SignInAsync();
        var first = await SessionOfAsync(await SignInOnDeviceAsync("phone-1"));

        var second = await SignInOnDeviceAsync("phone-1");

        Assert.Equal(1, second.ReplacedSessions);
        var earlier = await _serviceFactory
            .GetRequiredService<IRepo<AuthTokenEntity>>()
            .GetAsync(t => t.Id == first.Id);
        Assert.NotNull(earlier!.RevokedUtc);
        Assert.Null((await SessionOfAsync(second)).RevokedUtc);
    }

    [Fact]
    public async Task Redeem_OnTheSameDevice_InAnotherAccount_RevokesTheEarlierSession()
    {
        var (user, _) = await SignInAsync();
        var first = await SessionOfAsync(await SignInOnDeviceAsync("phone-1"));
        await EnterAnotherAccountAsync(user);

        var second = await SignInOnDeviceAsync("phone-1");

        Assert.Equal(1, second.ReplacedSessions);
        Assert.NotNull(
            (
                await _serviceFactory
                    .GetRequiredService<IRepo<AuthTokenEntity>>()
                    .GetAsync(t => t.Id == first.Id)
            )!.RevokedUtc
        );
    }

    [Fact]
    public async Task Redeem_OnAnotherDevice_LeavesTheEarlierSession()
    {
        await SignInAsync();
        var first = await SessionOfAsync(await SignInOnDeviceAsync("phone-1"));

        var second = await SignInOnDeviceAsync("phone-2");

        Assert.Equal(0, second.ReplacedSessions);
        Assert.Null(
            (
                await _serviceFactory
                    .GetRequiredService<IRepo<AuthTokenEntity>>()
                    .GetAsync(t => t.Id == first.Id)
            )!.RevokedUtc
        );
    }

    [Fact]
    public async Task Redeem_WithoutADeviceId_LeavesEarlierSessions()
    {
        await SignInAsync();
        var first = await SessionOfAsync(await SignInOnDeviceAsync(null));

        var second = await SignInOnDeviceAsync(null);

        Assert.Equal(0, second.ReplacedSessions);
        Assert.NotEqual(first.DeviceId, (await SessionOfAsync(second)).DeviceId);
        Assert.Null(
            (
                await _serviceFactory
                    .GetRequiredService<IRepo<AuthTokenEntity>>()
                    .GetAsync(t => t.Id == first.Id)
            )!.RevokedUtc
        );
    }

    [Fact]
    public async Task Redeem_ForAnotherClient_OnTheSameDevice_LeavesTheFirstClientsSession()
    {
        await SignInAsync();
        var first = await SessionOfAsync(await SignInOnDeviceAsync("phone-1"));

        var other = await SignInOnDeviceAsync("phone-1", "other-app");

        Assert.Equal(0, other.ReplacedSessions);
        Assert.NotEqual(first.DeviceId, (await SessionOfAsync(other)).DeviceId);
        Assert.Null(
            (
                await _serviceFactory
                    .GetRequiredService<IRepo<AuthTokenEntity>>()
                    .GetAsync(t => t.Id == first.Id)
            )!.RevokedUtc
        );
    }

    [Fact]
    public async Task Redeem_ForAnotherUser_OnTheSameDevice_LeavesTheFirstUsersSession()
    {
        await SignInAsync();
        var first = await SessionOfAsync(await SignInOnDeviceAsync("phone-1"));
        await SignInAsync(username: "bob");

        var other = await SignInOnDeviceAsync("phone-1");

        Assert.Equal(0, other.ReplacedSessions);
        Assert.Null(
            (
                await _serviceFactory
                    .GetRequiredService<IRepo<AuthTokenEntity>>()
                    .GetAsync(t => t.Id == first.Id)
            )!.RevokedUtc
        );
    }

    [Fact]
    public async Task Redeem_RefusesAnInvalidDeviceId()
    {
        await SignInAsync();
        var code = await IssueCodeAsync();

        var result = await _processor.RedeemAsync(
            RedeemRequest(code) with
            {
                DeviceId = "phone 1",
            }
        );

        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.ValidationError, result.ResultCode);
        Assert.Null(result.AuthToken);
    }

    [Fact]
    public async Task Redeem_WithoutOpenId_IssuesNoIdToken()
    {
        await SignInAsync();
        var code = await IssueCodeAsync();

        var result = await _processor.RedeemAsync(RedeemRequest(code));

        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.Success, result.ResultCode);
        Assert.Null(result.IdToken);
    }

    [Theory]
    [InlineData("not-a-code")]
    [InlineData("0196a1b2c3d4e5f60718293a4b5c6d7e.secret")]
    public async Task Redeem_RefusesAnUnknownCode(string code)
    {
        var result = await _processor.RedeemAsync(RedeemRequest(code));

        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.InvalidCodeError, result.ResultCode);
        Assert.Null(result.AuthToken);
    }

    [Fact]
    public async Task Redeem_RefusesTheRightIdWithTheWrongSecret()
    {
        await SignInAsync();
        var code = await IssueCodeAsync();

        var result = await _processor.RedeemAsync(RedeemRequest(code.Split('.')[0] + ".wrong"));

        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.InvalidCodeError, result.ResultCode);
    }

    [Fact]
    public async Task Redeem_RefusesAnExpiredCode()
    {
        await SignInAsync();
        var code = await IssueCodeAsync();
        _time.Advance(TimeSpan.FromSeconds(OAuthAuthorizationCodeEntity.CODE_TTL_SECONDS));

        var result = await _processor.RedeemAsync(RedeemRequest(code));

        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.CodeExpiredError, result.ResultCode);
    }

    [Fact]
    public async Task Redeem_RefusesAnotherClient()
    {
        await SignInAsync();
        var code = await IssueCodeAsync();

        var result = await _processor.RedeemAsync(
            RedeemRequest(code) with
            {
                OAuthClientId = "other-app",
            }
        );

        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.ClientMismatchError, result.ResultCode);
    }

    [Fact]
    public async Task Redeem_RefusesAnotherRedirectUri()
    {
        await SignInAsync();
        var code = await IssueCodeAsync();

        var result = await _processor.RedeemAsync(
            RedeemRequest(code) with
            {
                RedirectUri = REDIRECT_URI + "x",
            }
        );

        Assert.Equal(
            RedeemOAuthAuthorizationCodeResultCode.RedirectUriMismatchError,
            result.ResultCode
        );
    }

    [Fact]
    public async Task Redeem_RefusesAWrongVerifier()
    {
        await SignInAsync();
        var code = await IssueCodeAsync();

        var result = await _processor.RedeemAsync(
            RedeemRequest(code) with
            {
                CodeVerifier = new string('a', 43),
            }
        );

        Assert.Equal(
            RedeemOAuthAuthorizationCodeResultCode.VerifierMismatchError,
            result.ResultCode
        );
    }

    [Fact]
    public async Task Redeem_RefusesMissingFields()
    {
        var result = await _processor.RedeemAsync(
            new RedeemOAuthAuthorizationCodeRequest("code", "", REDIRECT_URI, VERIFIER, ISSUER)
        );

        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.ValidationError, result.ResultCode);
    }

    [Fact]
    public async Task Redeem_Twice_RefusesAndEndsTheFirstSession()
    {
        await SignInAsync();
        var code = await IssueCodeAsync();
        var first = await _processor.RedeemAsync(RedeemRequest(code));
        var firstTokenId = Guid.Parse(
            new JwtSecurityTokenHandler().ReadJwtToken(first.AuthToken).Id
        );

        var second = await _processor.RedeemAsync(RedeemRequest(code));

        Assert.Equal(
            RedeemOAuthAuthorizationCodeResultCode.CodeAlreadyRedeemedError,
            second.ResultCode
        );
        var session = await _serviceFactory
            .GetRequiredService<IRepo<AuthTokenEntity>>()
            .GetAsync(t => t.Id == firstTokenId);
        Assert.NotNull(session!.RevokedUtc);
    }

    [Fact]
    public async Task Redeem_RefusesWhenTheUserHasLeftTheAccount()
    {
        var (user, _) = await SignInAsync();
        var code = await IssueCodeAsync();
        var userRepo = _serviceFactory.GetRequiredService<IRepo<UserEntity>>();
        var stored = await userRepo.GetAsync(
            u => u.Id == user.Id,
            include: q => q.Include(u => u.Accounts)
        );
        stored!.Accounts!.Clear();
        await userRepo.UpdateAsync(stored);

        var result = await _processor.RedeemAsync(RedeemRequest(code));

        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.AccountAccessError, result.ResultCode);
    }

    private sealed class ControllableTimeProvider(DateTime utcNow) : TimeProvider
    {
        private DateTimeOffset _now = new(utcNow);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now = _now.Add(by);
    }
}
