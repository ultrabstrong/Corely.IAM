using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AutoFixture;
using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Accounts.Entities;
using Corely.IAM.OAuthAuthorizationCodes.Entities;
using Corely.IAM.Passkeys.Entities;
using Corely.IAM.Platform.Models;
using Corely.IAM.Platform.Providers;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.TotpAuths.Entities;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Models;
using Corely.IAM.Validators;
using Corely.Security.Hashing.Factories;
using Corely.Security.Secrets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Corely.IAM.UnitTests.Security.Processors;

public class AuthenticationProviderTests
{
    private const string VALID_USERNAME = "username";
    private const string VALID_EMAIL = "email@x.y";
    private const string TEST_DEVICE_ID = "test-device";

    private readonly Fixture _fixture = new();
    private readonly ServiceFactory _serviceFactory = new();
    private readonly AuthenticationProvider _authenticationProvider;

    public AuthenticationProviderTests()
    {
        _fixture.Behaviors.Add(new OmitOnRecursionBehavior());
        _fixture.Customize<AccountEntity>(c =>
            c.Without(a => a.SymmetricKeys)
                .Without(a => a.AsymmetricKeys)
                .Without(a => a.Users)
                .Without(a => a.Groups)
                .Without(a => a.Roles)
                .Without(a => a.Permissions)
        );

        _authenticationProvider = CreateAuthenticationProvider();
    }

    private AuthenticationProvider CreateAuthenticationProvider(
        TimeProvider? timeProvider = null,
        SecurityOptions? securityOptions = null
    ) =>
        new(
            _serviceFactory.GetRequiredService<IRepo<UserEntity>>(),
            _serviceFactory.GetRequiredService<IReadonlyRepo<AccountEntity>>(),
            _serviceFactory.GetRequiredService<IReadonlyRepo<TotpAuthEntity>>(),
            _serviceFactory.GetRequiredService<IReadonlyRepo<PasskeyEntity>>(),
            _serviceFactory.GetRequiredService<IPlatformAccessProvider>(),
            CreateSessionTokenProvider(timeProvider, securityOptions),
            _serviceFactory.GetRequiredService<ILogger<AuthenticationProvider>>(),
            timeProvider ?? TimeProvider.System
        );

    private SessionTokenProvider CreateSessionTokenProvider(
        TimeProvider? timeProvider = null,
        SecurityOptions? securityOptions = null
    ) =>
        new(
            _serviceFactory.GetRequiredService<IRepo<AuthTokenEntity>>(),
            _serviceFactory.GetRequiredService<IRepo<OAuthAuthorizationCodeEntity>>(),
            _serviceFactory.GetRequiredService<ISecurityProvider>(),
            FixedSecurityPolicyProvider.From(securityOptions ?? new SecurityOptions()),
            _serviceFactory.GetRequiredService<IHashProviderFactory>(),
            _serviceFactory.GetRequiredService<IamHashCodes>(),
            _serviceFactory.GetRequiredService<ISecretProvider>(),
            _serviceFactory.GetRequiredService<IRequestOriginProvider>(),
            _serviceFactory.GetRequiredService<IValidationProvider>(),
            _serviceFactory.GetRequiredService<ILogger<SessionTokenProvider>>(),
            timeProvider ?? TimeProvider.System
        );

    private async Task<UserEntity> CreateUserAsync(List<AccountEntity>? accounts = null)
    {
        var userRepo = _serviceFactory.GetRequiredService<IRepo<UserEntity>>();
        var securityProcessor = _serviceFactory.GetRequiredService<ISecurityProvider>();

        var signatureKey = securityProcessor.GetAsymmetricSignatureKeyEncryptedWithSystemKey();

        var user = new UserEntity
        {
            Username = VALID_USERNAME,
            Email = VALID_EMAIL,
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
            Accounts = accounts ?? [.. _fixture.CreateMany<AccountEntity>()],
            Groups = [],
            Roles = [],
        };
        var created = await userRepo.CreateAsync(user);
        return created;
    }

    private async Task<AccountEntity> CreateAccountAsync()
    {
        var accountRepo = _serviceFactory.GetRequiredService<IRepo<AccountEntity>>();
        var account = new AccountEntity
        {
            AccountName = _fixture.Create<string>(),
            Id = Guid.CreateVersion7(),
        };
        var created = await accountRepo.CreateAsync(account);
        return created;
    }

    [Fact]
    public async Task GetUserAuthToken_ReturnsSuccess()
    {
        var userEntity = await CreateUserAsync();

        var authTokenResult = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        Assert.Equal(UserAuthTokenResultCode.Success, authTokenResult.ResultCode);
        Assert.NotNull(authTokenResult.Token);
        Assert.NotNull(authTokenResult.AvailableAccounts);

        var tokenHandler = new JwtSecurityTokenHandler();
        var jwtToken = tokenHandler.ReadJwtToken(authTokenResult.Token);

        Assert.Equal(typeof(AuthenticationProvider).FullName, jwtToken.Issuer);
        Assert.Equal(SessionTokenProvider.AUDIENCE, jwtToken.Audiences.First());
        Assert.Contains(
            jwtToken.Claims,
            c => c.Type == JwtRegisteredClaimNames.Sub && c.Value == userEntity.Id.ToString()
        );
        Assert.Contains(jwtToken.Claims, c => c.Type == JwtRegisteredClaimNames.Jti);
        Assert.Contains(jwtToken.Claims, c => c.Type == JwtRegisteredClaimNames.Iat);
    }

    [Fact]
    public async Task GetUserAuthToken_ReturnsUserNotFound_WhenUserDNE()
    {
        var result = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(Guid.CreateVersion7(), TEST_DEVICE_ID)
        );

        Assert.Equal(UserAuthTokenResultCode.UserNotFoundError, result.ResultCode);
        Assert.Null(result.Token);
    }

    [Fact]
    public async Task GetUserAuthToken_ReturnsSignatureKeyNotFound_WhenNoSignatureKey()
    {
        var userEntity = await CreateUserAsync();
        userEntity.SymmetricKeys!.Clear();
        userEntity.AsymmetricKeys!.Clear();

        var result = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        Assert.Equal(UserAuthTokenResultCode.SignatureKeyNotFoundError, result.ResultCode);
        Assert.Null(result.Token);
    }

    [Fact]
    public async Task GetUserAuthToken_ReturnsAccountNotFound_WhenAccountNotBelongsToUser()
    {
        var userEntity = await CreateUserAsync();
        var account = await CreateAccountAsync();

        var result = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account.Id)
        );

        Assert.Equal(UserAuthTokenResultCode.AccountNotFoundError, result.ResultCode);
        Assert.Null(result.Token);
    }

    [Fact]
    public async Task GetUserAuthToken_ReturnsSuccess_WithValidAccount()
    {
        var account = await CreateAccountAsync();
        var userEntity = await CreateUserAsync([account]);

        var result = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account.Id)
        );

        Assert.Equal(UserAuthTokenResultCode.Success, result.ResultCode);
        Assert.NotNull(result.Token);
        Assert.NotNull(result.TokenId);
        Assert.NotNull(result.CurrentAccount);
        Assert.Equal(account.Id, result.CurrentAccount.Id);
        Assert.Contains(result.AvailableAccounts, a => a.Id == account.Id);
    }

    [Fact]
    public async Task GetUserAuthToken_SetsAccountIdOnTokenEntity()
    {
        var account = await CreateAccountAsync();
        var userEntity = await CreateUserAsync([account]);

        var result = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account.Id)
        );

        var authTokenRepo = _serviceFactory.GetRequiredService<IRepo<AuthTokenEntity>>();
        var tokenEntity = await authTokenRepo.GetAsync(t => t.Id == result.TokenId);

        Assert.NotNull(tokenEntity);
        Assert.Equal(account.Id, tokenEntity.AccountId);
    }

    [Fact]
    public async Task GetUserAuthToken_SetsNullAccountIdOnTokenEntity_WhenNoAccountSpecified()
    {
        var userEntity = await CreateUserAsync();

        var result = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var authTokenRepo = _serviceFactory.GetRequiredService<IRepo<AuthTokenEntity>>();
        var tokenEntity = await authTokenRepo.GetAsync(t => t.Id == result.TokenId);

        Assert.NotNull(tokenEntity);
        Assert.Null(tokenEntity.AccountId);
    }

    [Fact]
    public async Task GetUserAuthToken_RevokesExistingTokenForSameUserAndAccount()
    {
        var account = await CreateAccountAsync();
        var userEntity = await CreateUserAsync([account]);

        var firstToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account.Id)
        );

        var secondToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account.Id)
        );

        var firstValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            firstToken.Token!
        );
        var secondValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            secondToken.Token!
        );

        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            firstValidation.ResultCode
        );
        Assert.Equal(UserAuthTokenValidationResultCode.Success, secondValidation.ResultCode);
    }

    [Fact]
    public async Task GetUserAuthToken_RevokesExistingTokenForSameUserWithNullAccount()
    {
        var userEntity = await CreateUserAsync();

        var firstToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var secondToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var firstValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            firstToken.Token!
        );
        var secondValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            secondToken.Token!
        );

        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            firstValidation.ResultCode
        );
        Assert.Equal(UserAuthTokenValidationResultCode.Success, secondValidation.ResultCode);
    }

    [Fact]
    public async Task GetUserAuthToken_DoesNotRevokeTokenForDifferentAccount()
    {
        var account1 = await CreateAccountAsync();
        var account2 = await CreateAccountAsync();
        var userEntity = await CreateUserAsync([account1, account2]);

        var tokenForAccount1 = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account1.Id)
        );

        Assert.Equal(UserAuthTokenResultCode.Success, tokenForAccount1.ResultCode);
        Assert.NotNull(tokenForAccount1.CurrentAccount);
        Assert.Equal(account1.Id, tokenForAccount1.CurrentAccount.Id);

        var tokenForAccount2 = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account2.Id)
        );

        Assert.Equal(UserAuthTokenResultCode.Success, tokenForAccount2.ResultCode);
        Assert.NotNull(tokenForAccount2.CurrentAccount);
        Assert.Equal(account2.Id, tokenForAccount2.CurrentAccount.Id);

        Assert.NotEqual(account1.Id, account2.Id);

        var authTokenRepo = _serviceFactory.GetRequiredService<IRepo<AuthTokenEntity>>();
        var token1Entity = await authTokenRepo.GetAsync(t => t.Id == tokenForAccount1.TokenId);
        var token2Entity = await authTokenRepo.GetAsync(t => t.Id == tokenForAccount2.TokenId);

        Assert.NotNull(token1Entity);
        Assert.NotNull(token2Entity);
        Assert.Equal(account1.Id, token1Entity.AccountId);
        Assert.Equal(account2.Id, token2Entity.AccountId);
        Assert.Null(token1Entity.RevokedUtc);
        Assert.Null(token2Entity.RevokedUtc);

        var validation1 = await _authenticationProvider.ValidateUserAuthTokenAsync(
            tokenForAccount1.Token!
        );
        var validation2 = await _authenticationProvider.ValidateUserAuthTokenAsync(
            tokenForAccount2.Token!
        );

        Assert.Equal(UserAuthTokenValidationResultCode.Success, validation1.ResultCode);
        Assert.Equal(UserAuthTokenValidationResultCode.Success, validation2.ResultCode);
    }

    [Fact]
    public async Task GetUserAuthToken_DoesNotRevokeNullAccountToken_WhenSwitchingToAccount()
    {
        var account = await CreateAccountAsync();
        var userEntity = await CreateUserAsync([account]);

        var tokenWithoutAccount = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var tokenWithAccount = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account.Id)
        );

        var validationWithoutAccount = await _authenticationProvider.ValidateUserAuthTokenAsync(
            tokenWithoutAccount.Token!
        );
        var validationWithAccount = await _authenticationProvider.ValidateUserAuthTokenAsync(
            tokenWithAccount.Token!
        );

        Assert.Equal(
            UserAuthTokenValidationResultCode.Success,
            validationWithoutAccount.ResultCode
        );
        Assert.Equal(UserAuthTokenValidationResultCode.Success, validationWithAccount.ResultCode);
    }

    [Fact]
    public async Task GetUserAuthToken_SetsDeviceIdOnTokenEntity()
    {
        var userEntity = await CreateUserAsync();
        var deviceId = "test-device-123";

        var result = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, deviceId)
        );

        var authTokenRepo = _serviceFactory.GetRequiredService<IRepo<AuthTokenEntity>>();
        var tokenEntity = await authTokenRepo.GetAsync(t => t.Id == result.TokenId);

        Assert.NotNull(tokenEntity);
        Assert.Equal(deviceId, tokenEntity.DeviceId);
    }

    [Fact]
    public async Task GetUserAuthToken_RevokesExistingTokenForSameUserAccountAndDevice()
    {
        var account = await CreateAccountAsync();
        var userEntity = await CreateUserAsync([account]);
        var deviceId = "test-device-456";

        var firstToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, deviceId, account.Id)
        );

        var secondToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, deviceId, account.Id)
        );

        var firstValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            firstToken.Token!
        );
        var secondValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            secondToken.Token!
        );

        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            firstValidation.ResultCode
        );
        Assert.Equal(UserAuthTokenValidationResultCode.Success, secondValidation.ResultCode);
    }

    [Fact]
    public async Task GetUserAuthToken_DoesNotRevokeTokenForDifferentDevice()
    {
        var userEntity = await CreateUserAsync();
        var device1 = "device-1";
        var device2 = "device-2";

        var tokenForDevice1 = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, device1)
        );

        var tokenForDevice2 = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, device2)
        );

        var validation1 = await _authenticationProvider.ValidateUserAuthTokenAsync(
            tokenForDevice1.Token!
        );
        var validation2 = await _authenticationProvider.ValidateUserAuthTokenAsync(
            tokenForDevice2.Token!
        );

        Assert.Equal(UserAuthTokenValidationResultCode.Success, validation1.ResultCode);
        Assert.Equal(UserAuthTokenValidationResultCode.Success, validation2.ResultCode);
    }

    [Fact]
    public async Task ValidateUserAuthToken_ReturnsSuccess_WithValidToken()
    {
        var userEntity = await CreateUserAsync();
        var authTokenResult = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var validationResult = await _authenticationProvider.ValidateUserAuthTokenAsync(
            authTokenResult.Token!
        );

        Assert.Equal(UserAuthTokenValidationResultCode.Success, validationResult.ResultCode);
        Assert.NotNull(validationResult.User);
        Assert.Equal(userEntity.Id, validationResult.User.Id);
        Assert.Null(validationResult.CurrentAccount);
        Assert.Equal(
            userEntity.Accounts!.Select(a => a.Id).OrderBy(id => id),
            validationResult.AvailableAccounts.Select(a => a.Id).OrderBy(id => id)
        );
        Assert.Equal(
            authTokenResult.AvailableAccounts!.Select(a => a.Id).OrderBy(id => id),
            validationResult.AvailableAccounts.Select(a => a.Id).OrderBy(id => id)
        );
    }

    [Fact]
    public async Task ValidateUserAuthToken_ReturnsInvalidTokenFormat_WithInvalidTokenFormat()
    {
        var validationResult = await _authenticationProvider.ValidateUserAuthTokenAsync(
            "not-a-jwt"
        );

        Assert.Equal(
            UserAuthTokenValidationResultCode.InvalidTokenFormat,
            validationResult.ResultCode
        );
        Assert.Null(validationResult.User);
        Assert.Null(validationResult.CurrentAccount);
        Assert.Empty(validationResult.AvailableAccounts);
    }

    [Fact]
    public async Task ValidateUserAuthToken_ReturnsTokenValidationFailed_WhenSignatureInvalid()
    {
        var userEntity = await CreateUserAsync();
        var authTokenResult = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var validationResult = await _authenticationProvider.ValidateUserAuthTokenAsync(
            authTokenResult.Token! + "tampered"
        );

        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            validationResult.ResultCode
        );
        Assert.Null(validationResult.User);
        Assert.Null(validationResult.CurrentAccount);
        Assert.Empty(validationResult.AvailableAccounts);
    }

    [Fact]
    public async Task ValidateUserAuthToken_ReturnsMissingUserIdClaim_WhenNoSubClaim()
    {
        var token = new JwtSecurityToken(
            claims: [new Claim(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString())],
            expires: DateTime.UtcNow.AddHours(1)
        );
        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        var validationResult = await _authenticationProvider.ValidateUserAuthTokenAsync(
            tokenString
        );

        Assert.Equal(
            UserAuthTokenValidationResultCode.MissingUserIdClaim,
            validationResult.ResultCode
        );
        Assert.Null(validationResult.User);
        Assert.Null(validationResult.CurrentAccount);
        Assert.Empty(validationResult.AvailableAccounts);
    }

    [Fact]
    public async Task ValidateUserAuthToken_ReturnsMissingUserIdClaim_WhenSubClaimNotGuid()
    {
        var token = new JwtSecurityToken(
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, "123"),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString()),
            ],
            expires: DateTime.UtcNow.AddHours(1)
        );
        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        var validationResult = await _authenticationProvider.ValidateUserAuthTokenAsync(
            tokenString
        );

        Assert.Equal(
            UserAuthTokenValidationResultCode.MissingUserIdClaim,
            validationResult.ResultCode
        );
        Assert.Null(validationResult.User);
        Assert.Null(validationResult.CurrentAccount);
        Assert.Empty(validationResult.AvailableAccounts);
    }

    [Fact]
    public async Task ValidateUserAuthToken_ReturnsTokenValidationFailed_WhenNoJtiClaim()
    {
        var token = new JwtSecurityToken(
            claims: [new Claim(JwtRegisteredClaimNames.Sub, Guid.CreateVersion7().ToString())],
            expires: DateTime.UtcNow.AddHours(1)
        );
        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        var validationResult = await _authenticationProvider.ValidateUserAuthTokenAsync(
            tokenString
        );

        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            validationResult.ResultCode
        );
        Assert.Null(validationResult.User);
        Assert.Null(validationResult.CurrentAccount);
        Assert.Empty(validationResult.AvailableAccounts);
    }

    [Fact]
    public async Task ValidateUserAuthToken_ReturnsTokenValidationFailed_WhenTokenNotTracked()
    {
        var userEntity = await CreateUserAsync();

        var token = new JwtSecurityToken(
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, userEntity.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString()),
            ],
            expires: DateTime.UtcNow.AddHours(1)
        );
        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        var validationResult = await _authenticationProvider.ValidateUserAuthTokenAsync(
            tokenString
        );

        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            validationResult.ResultCode
        );
        Assert.Null(validationResult.User);
        Assert.Null(validationResult.CurrentAccount);
        Assert.Empty(validationResult.AvailableAccounts);
    }

    [Fact]
    public async Task ValidateUserAuthToken_ReturnsTokenValidationFailed_WhenTokenRevoked()
    {
        var userEntity = await CreateUserAsync();
        var authTokenResult = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var tokenHandler = new JwtSecurityTokenHandler();
        var jwtToken = tokenHandler.ReadJwtToken(authTokenResult.Token!);
        var tokenId = jwtToken.Claims.First(c => c.Type == JwtRegisteredClaimNames.Jti).Value;

        var revokeRequest = new RevokeUserAuthTokenRequest(userEntity.Id, tokenId, TEST_DEVICE_ID);
        await _authenticationProvider.RevokeUserAuthTokenAsync(revokeRequest);

        var validationResult = await _authenticationProvider.ValidateUserAuthTokenAsync(
            authTokenResult.Token!
        );

        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            validationResult.ResultCode
        );
        Assert.Null(validationResult.User);
        Assert.Null(validationResult.CurrentAccount);
        Assert.Empty(validationResult.AvailableAccounts);
    }

    [Fact]
    public async Task RevokeUserAuthToken_ReturnsTrue_WhenTokenRevoked()
    {
        var userEntity = await CreateUserAsync();
        var authTokenResult = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var tokenHandler = new JwtSecurityTokenHandler();
        var jwtToken = tokenHandler.ReadJwtToken(authTokenResult.Token!);
        var tokenId = jwtToken.Claims.First(c => c.Type == JwtRegisteredClaimNames.Jti).Value;

        var revokeRequest = new RevokeUserAuthTokenRequest(userEntity.Id, tokenId, TEST_DEVICE_ID);
        var result = await _authenticationProvider.RevokeUserAuthTokenAsync(revokeRequest);

        Assert.True(result);
    }

    [Fact]
    public async Task RevokeUserAuthToken_ReturnsFalse_WhenTokenNotFound()
    {
        var revokeRequest = new RevokeUserAuthTokenRequest(
            Guid.CreateVersion7(),
            "non-existent-token-id",
            TEST_DEVICE_ID
        );
        var result = await _authenticationProvider.RevokeUserAuthTokenAsync(revokeRequest);

        Assert.False(result);
    }

    [Fact]
    public async Task GetUserAuthToken_IncludesDeviceIdClaim_InJwtToken()
    {
        var userEntity = await CreateUserAsync();
        var deviceId = "test-device-claim-check";

        var result = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, deviceId)
        );

        Assert.Equal(UserAuthTokenResultCode.Success, result.ResultCode);
        Assert.NotNull(result.Token);

        var tokenHandler = new JwtSecurityTokenHandler();
        var jwtToken = tokenHandler.ReadJwtToken(result.Token);

        var deviceIdClaim = jwtToken.Claims.FirstOrDefault(c =>
            c.Type == SessionTokenProvider.DEVICE_ID_CLAIM
        );
        Assert.NotNull(deviceIdClaim);
        Assert.Equal(deviceId, deviceIdClaim.Value);
    }

    [Fact]
    public async Task ValidateUserAuthToken_ReturnsDeviceId_FromJwtToken()
    {
        var userEntity = await CreateUserAsync();
        var deviceId = "test-device-validation-check";

        var authTokenResult = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, deviceId)
        );

        var validationResult = await _authenticationProvider.ValidateUserAuthTokenAsync(
            authTokenResult.Token!
        );

        Assert.Equal(UserAuthTokenValidationResultCode.Success, validationResult.ResultCode);
        Assert.Equal(deviceId, validationResult.DeviceId);
    }

    [Fact]
    public async Task RevokeAllUserAuthTokens_RevokesAllTokens()
    {
        var userEntity = await CreateUserAsync();

        var token1 = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-1")
        );
        var token2 = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-2")
        );

        await _authenticationProvider.RevokeAllUserAuthTokensAsync(userEntity.Id);

        var validation1 = await _authenticationProvider.ValidateUserAuthTokenAsync(token1.Token!);
        var validation2 = await _authenticationProvider.ValidateUserAuthTokenAsync(token2.Token!);

        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            validation1.ResultCode
        );
        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            validation2.ResultCode
        );
    }

    [Fact]
    public async Task ListUserSessions_ReturnsActiveSessions_SortedWithCurrentFirst()
    {
        var account = await CreateAccountAsync();
        var userEntity = await CreateUserAsync([account]);

        var currentToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account.Id)
        );
        await Task.Delay(5);
        await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "other-device")
        );

        var sessions = await _authenticationProvider.ListUserSessionsAsync(
            userEntity.Id,
            currentToken.TokenId
        );

        Assert.Equal(2, sessions.Count);
        Assert.True(sessions[0].IsCurrentSession);
        Assert.Equal(currentToken.TokenId, sessions[0].SessionId);
    }

    [Fact]
    public async Task RevokeUserAuthTokenById_ReturnsTrue_WhenTokenExists()
    {
        var userEntity = await CreateUserAsync();
        var authTokenResult = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var result = await _authenticationProvider.RevokeUserAuthTokenByIdAsync(
            userEntity.Id,
            authTokenResult.TokenId!.Value
        );

        Assert.True(result);
    }

    [Fact]
    public async Task RevokeOtherUserAuthTokens_RevokesAllExceptCurrentToken()
    {
        var account = await CreateAccountAsync();
        var userEntity = await CreateUserAsync([account]);

        var currentToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account.Id)
        );
        var otherToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "other-device")
        );

        var result = await _authenticationProvider.RevokeOtherUserAuthTokensAsync(
            userEntity.Id,
            currentToken.TokenId!.Value
        );

        Assert.True(result);

        var currentValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            currentToken.Token!
        );
        var otherValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            otherToken.Token!
        );

        Assert.Equal(UserAuthTokenValidationResultCode.Success, currentValidation.ResultCode);
        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            otherValidation.ResultCode
        );
    }

    private (AuthenticationProvider Provider, Action<int> Advance) CreateClockedProvider(
        SecurityOptions? securityOptions = null
    )
    {
        var currentTime = DateTimeOffset.UtcNow;
        var timeProviderMock = new Mock<TimeProvider>();
        timeProviderMock.Setup(t => t.GetUtcNow()).Returns(() => currentTime);
        return (
            CreateAuthenticationProvider(timeProviderMock.Object, securityOptions),
            seconds => currentTime = currentTime.AddSeconds(seconds)
        );
    }

    private async Task<AuthTokenEntity> TrackedTokenAsync(Guid tokenId) =>
        (
            await _serviceFactory
                .GetRequiredService<IRepo<AuthTokenEntity>>()
                .GetAsync(t => t.Id == tokenId)
        )!;

    [Fact]
    public async Task GetUserAuthToken_ReturnsARefreshTokenForItsOwnRow()
    {
        var userEntity = await CreateUserAsync();

        var authToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        Assert.True(RefreshToken.TryParse(authToken.RefreshToken, out var refreshToken));
        Assert.Equal(authToken.TokenId, refreshToken.TokenId);
        var tracked = await TrackedTokenAsync(authToken.TokenId!.Value);
        Assert.Equal(tracked.RefreshExpiresUtc, authToken.RefreshExpiresUtc);
        Assert.DoesNotContain(refreshToken.Secret, tracked.RefreshSecretHash);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_RotatesTokenAndKeepsTheSession()
    {
        var account = await CreateAccountAsync();
        var userEntity = await CreateUserAsync([account]);
        var initialToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account.Id)
        );

        var renewResult = await _authenticationProvider.RenewUserAuthTokenAsync(
            initialToken.RefreshToken!
        );

        Assert.Equal(RenewUserAuthTokenResultCode.Success, renewResult.ResultCode);
        Assert.NotNull(renewResult.Token);
        Assert.NotEqual(initialToken.TokenId, renewResult.TokenId);
        Assert.NotEqual(initialToken.RefreshToken, renewResult.RefreshToken);

        var oldValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            initialToken.Token!
        );
        var newValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            renewResult.Token!
        );
        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            oldValidation.ResultCode
        );
        Assert.Equal(UserAuthTokenValidationResultCode.Success, newValidation.ResultCode);

        var initialRow = await TrackedTokenAsync(initialToken.TokenId!.Value);
        var renewedRow = await TrackedTokenAsync(renewResult.TokenId!.Value);
        Assert.Equal(renewResult.TokenId, initialRow.ReplacedByTokenId);
        Assert.Equal(initialRow.SessionId, renewedRow.SessionId);
        Assert.Equal(initialRow.SessionStartedUtc, renewedRow.SessionStartedUtc);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_RefusesTheAccessToken()
    {
        var userEntity = await CreateUserAsync();
        var authToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var renewResult = await _authenticationProvider.RenewUserAuthTokenAsync(authToken.Token!);

        Assert.Equal(RenewUserAuthTokenResultCode.TokenValidationFailed, renewResult.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_RefusesAWrongSecret()
    {
        var userEntity = await CreateUserAsync();
        var authToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var renewResult = await _authenticationProvider.RenewUserAuthTokenAsync(
            new RefreshToken(authToken.TokenId!.Value, "wrong-secret").ToString()
        );

        Assert.Equal(RenewUserAuthTokenResultCode.TokenValidationFailed, renewResult.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_ReturnsSessionExpiredError_WhenSessionTtlElapsed()
    {
        var (authenticationProvider, advance) = CreateClockedProvider(
            new SecurityOptions { AuthTokenTtlSeconds = 60, AuthSessionTtlSeconds = 10 }
        );
        var userEntity = await CreateUserAsync();
        var authToken = await authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        advance(11);

        var renewResult = await authenticationProvider.RenewUserAuthTokenAsync(
            authToken.RefreshToken!
        );

        Assert.Equal(RenewUserAuthTokenResultCode.SessionExpiredError, renewResult.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_ReturnsSessionExpiredError_WhenIdleTimeoutElapsed()
    {
        var (authenticationProvider, advance) = CreateClockedProvider(
            new SecurityOptions
            {
                AuthTokenTtlSeconds = 300,
                AuthSessionIdleTimeoutSeconds = 600,
                AuthSessionTtlSeconds = 86400,
            }
        );
        var userEntity = await CreateUserAsync();
        var authToken = await authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        advance(500);
        var renewed = await authenticationProvider.RenewUserAuthTokenAsync(authToken.RefreshToken!);
        advance(601);

        var idleRenewal = await authenticationProvider.RenewUserAuthTokenAsync(
            renewed.RefreshToken!
        );

        Assert.Equal(RenewUserAuthTokenResultCode.Success, renewed.ResultCode);
        Assert.Equal(RenewUserAuthTokenResultCode.SessionExpiredError, idleRenewal.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_RefusesReuseWithinGrace_WithoutEndingTheSession()
    {
        var userEntity = await CreateUserAsync();
        var authToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var firstRenewResult = await _authenticationProvider.RenewUserAuthTokenAsync(
            authToken.RefreshToken!
        );
        var secondRenewResult = await _authenticationProvider.RenewUserAuthTokenAsync(
            authToken.RefreshToken!
        );

        Assert.Equal(RenewUserAuthTokenResultCode.Success, firstRenewResult.ResultCode);
        Assert.Equal(
            RenewUserAuthTokenResultCode.RefreshTokenAlreadyRotatedError,
            secondRenewResult.ResultCode
        );
        var renewedValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            firstRenewResult.Token!
        );
        Assert.Equal(UserAuthTokenValidationResultCode.Success, renewedValidation.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_ReuseAfterGrace_EndsTheWholeSession()
    {
        var (authenticationProvider, advance) = CreateClockedProvider(
            new SecurityOptions { RefreshReuseGraceSeconds = 30 }
        );
        var userEntity = await CreateUserAsync();
        var authToken = await authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        var renewed = await authenticationProvider.RenewUserAuthTokenAsync(authToken.RefreshToken!);
        advance(31);

        var reuse = await authenticationProvider.RenewUserAuthTokenAsync(authToken.RefreshToken!);
        var renewedRefresh = await authenticationProvider.RenewUserAuthTokenAsync(
            renewed.RefreshToken!
        );

        Assert.Equal(RenewUserAuthTokenResultCode.RefreshTokenReusedError, reuse.ResultCode);
        Assert.Equal(RenewUserAuthTokenResultCode.TokenValidationFailed, renewedRefresh.ResultCode);
        var renewedValidation = await authenticationProvider.ValidateUserAuthTokenAsync(
            renewed.Token!
        );
        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            renewedValidation.ResultCode
        );
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_ReuseLeavesOtherSessionsIntact()
    {
        var noGrace = CreateAuthenticationProvider(
            securityOptions: new SecurityOptions { RefreshReuseGraceSeconds = 0 }
        );
        var userEntity = await CreateUserAsync();
        var stolen = await noGrace.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-a")
        );
        var other = await noGrace.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-b")
        );
        await noGrace.RenewUserAuthTokenAsync(stolen.RefreshToken!);

        var reuse = await noGrace.RenewUserAuthTokenAsync(stolen.RefreshToken!);

        Assert.Equal(RenewUserAuthTokenResultCode.RefreshTokenReusedError, reuse.ResultCode);
        var otherValidation = await noGrace.ValidateUserAuthTokenAsync(other.Token!);
        Assert.Equal(UserAuthTokenValidationResultCode.Success, otherValidation.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_LeavesOtherDeviceTokensIntact()
    {
        var userEntity = await CreateUserAsync();
        var deviceAToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-a")
        );
        var deviceBToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-b")
        );

        var renewResult = await _authenticationProvider.RenewUserAuthTokenAsync(
            deviceAToken.RefreshToken!
        );

        Assert.Equal(RenewUserAuthTokenResultCode.Success, renewResult.ResultCode);

        var deviceBValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            deviceBToken.Token!
        );
        Assert.Equal(UserAuthTokenValidationResultCode.Success, deviceBValidation.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_RenewsEachDeviceIndependently()
    {
        var userEntity = await CreateUserAsync();
        var deviceAToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-a")
        );
        var deviceBToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-b")
        );

        var renewA = await _authenticationProvider.RenewUserAuthTokenAsync(
            deviceAToken.RefreshToken!
        );
        var renewB = await _authenticationProvider.RenewUserAuthTokenAsync(
            deviceBToken.RefreshToken!
        );

        Assert.Equal(RenewUserAuthTokenResultCode.Success, renewA.ResultCode);
        Assert.Equal(RenewUserAuthTokenResultCode.Success, renewB.ResultCode);
        Assert.Equal("device-a", renewA.DeviceId);
        Assert.Equal("device-b", renewB.DeviceId);
        Assert.NotEqual(renewA.TokenId, renewB.TokenId);

        var validationA = await _authenticationProvider.ValidateUserAuthTokenAsync(renewA.Token!);
        var validationB = await _authenticationProvider.ValidateUserAuthTokenAsync(renewB.Token!);
        Assert.Equal(UserAuthTokenValidationResultCode.Success, validationA.ResultCode);
        Assert.Equal(UserAuthTokenValidationResultCode.Success, validationB.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_Fails_AfterAllTokensRevoked()
    {
        var userEntity = await CreateUserAsync();
        var authToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        await _authenticationProvider.RevokeAllUserAuthTokensAsync(userEntity.Id);

        var renewResult = await _authenticationProvider.RenewUserAuthTokenAsync(
            authToken.RefreshToken!
        );

        Assert.Equal(RenewUserAuthTokenResultCode.TokenValidationFailed, renewResult.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_Fails_AfterOtherSessionsRevokedFromAnotherDevice()
    {
        var userEntity = await CreateUserAsync();
        var currentToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-a")
        );
        var otherToken = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-b")
        );

        var revoked = await _authenticationProvider.RevokeOtherUserAuthTokensAsync(
            userEntity.Id,
            currentToken.TokenId!.Value
        );
        Assert.True(revoked);

        var renewRevoked = await _authenticationProvider.RenewUserAuthTokenAsync(
            otherToken.RefreshToken!
        );
        var renewCurrent = await _authenticationProvider.RenewUserAuthTokenAsync(
            currentToken.RefreshToken!
        );

        Assert.Equal(RenewUserAuthTokenResultCode.TokenValidationFailed, renewRevoked.ResultCode);
        Assert.Equal(RenewUserAuthTokenResultCode.Success, renewCurrent.ResultCode);
    }

    [Fact]
    public async Task RevokeAllUserAuthTokensAsync_KeepsTheExceptedToken()
    {
        var userEntity = await CreateUserAsync();
        var kept = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-a")
        );
        var other = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-b")
        );

        await _authenticationProvider.RevokeAllUserAuthTokensAsync(userEntity.Id, kept.TokenId);

        var keptValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(kept.Token!);
        var otherValidation = await _authenticationProvider.ValidateUserAuthTokenAsync(
            other.Token!
        );
        Assert.Equal(UserAuthTokenValidationResultCode.Success, keptValidation.ResultCode);
        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            otherValidation.ResultCode
        );
    }

    [Fact]
    public async Task DeleteExpiredAsync_DeletesOnlyRowsPastTheirRefreshExpiry()
    {
        var securityOptions = new SecurityOptions
        {
            AuthTokenTtlSeconds = 300,
            AuthSessionIdleTimeoutSeconds = 600,
        };
        var currentTime = DateTimeOffset.UtcNow;
        var timeProviderMock = new Mock<TimeProvider>();
        timeProviderMock.Setup(t => t.GetUtcNow()).Returns(() => currentTime);
        var authenticationProvider = CreateAuthenticationProvider(
            timeProviderMock.Object,
            securityOptions
        );
        var sessionTokenProvider = CreateSessionTokenProvider(
            timeProviderMock.Object,
            securityOptions
        );
        void advance(int seconds) => currentTime = currentTime.AddSeconds(seconds);
        var userEntity = await CreateUserAsync();
        var expiring = await authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-a")
        );
        advance(400);
        var live = await authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-b")
        );
        advance(201);

        var deleted = await sessionTokenProvider.DeleteExpiredAsync();

        Assert.Equal(1, deleted);
        var repo = _serviceFactory.GetRequiredService<IRepo<AuthTokenEntity>>();
        Assert.Null(await repo.GetAsync(t => t.Id == expiring.TokenId));
        Assert.NotNull(await repo.GetAsync(t => t.Id == live.TokenId));
    }

    [Fact]
    public async Task RevokeAllUserAuthTokensAsync_RevokesTokensAcrossEveryDevice()
    {
        var userEntity = await CreateUserAsync();
        var tokens = new List<UserAuthTokenResult>();
        foreach (var deviceId in new[] { "device-a", "device-b", "device-c" })
        {
            tokens.Add(
                await _authenticationProvider.GetUserAuthTokenAsync(
                    new GetUserAuthTokenRequest(userEntity.Id, deviceId)
                )
            );
        }

        await _authenticationProvider.RevokeAllUserAuthTokensAsync(userEntity.Id);

        foreach (var token in tokens)
        {
            var validation = await _authenticationProvider.ValidateUserAuthTokenAsync(token.Token!);
            Assert.Equal(
                UserAuthTokenValidationResultCode.TokenValidationFailed,
                validation.ResultCode
            );
        }
    }

    [Fact]
    public async Task GetUserAuthToken_ContinuingAToken_KeepsItsSessionAndSpendsIt()
    {
        var account = await CreateAccountAsync();
        var userEntity = await CreateUserAsync([account]);
        var signedIn = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );

        var switched = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account.Id, signedIn.TokenId)
        );

        Assert.Equal(UserAuthTokenResultCode.Success, switched.ResultCode);
        var signedInRow = await TrackedTokenAsync(signedIn.TokenId!.Value);
        var switchedRow = await TrackedTokenAsync(switched.TokenId!.Value);
        Assert.Equal(signedInRow.SessionId, switchedRow.SessionId);
        Assert.Equal(signedInRow.SessionStartedUtc, switchedRow.SessionStartedUtc);
        Assert.Equal(switched.TokenId, signedInRow.ReplacedByTokenId);
        Assert.NotNull(signedInRow.RevokedUtc);
    }

    [Fact]
    public async Task GetUserAuthToken_ContinuingARevokedToken_IsRefused()
    {
        var account = await CreateAccountAsync();
        var userEntity = await CreateUserAsync([account]);
        var signedIn = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        await _authenticationProvider.RevokeAllUserAuthTokensAsync(userEntity.Id);

        var switched = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account.Id, signedIn.TokenId)
        );

        Assert.Equal(UserAuthTokenResultCode.SessionNotFoundError, switched.ResultCode);
        Assert.Null(switched.Token);
    }

    [Fact]
    public async Task GetUserAuthToken_ContinuingAnotherUsersToken_IsRefused()
    {
        var account = await CreateAccountAsync();
        var owner = await CreateUserAsync([account]);
        var signedIn = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(owner.Id, TEST_DEVICE_ID)
        );

        var switched = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(
                Guid.CreateVersion7(),
                TEST_DEVICE_ID,
                null,
                signedIn.TokenId
            )
        );

        Assert.NotEqual(UserAuthTokenResultCode.Success, switched.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_RefreshTokenSpentBySwitch_EndsTheSessionWhenReused()
    {
        var (authenticationProvider, advance) = CreateClockedProvider();
        var account = await CreateAccountAsync();
        var userEntity = await CreateUserAsync([account]);
        var signedIn = await authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        var switched = await authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID, account.Id, signedIn.TokenId)
        );
        advance(SecurityPolicy.REFRESH_REUSE_GRACE_SECONDS_DEFAULT + 1);

        var reuse = await authenticationProvider.RenewUserAuthTokenAsync(signedIn.RefreshToken!);

        Assert.Equal(RenewUserAuthTokenResultCode.RefreshTokenReusedError, reuse.ResultCode);
        var switchedValidation = await authenticationProvider.ValidateUserAuthTokenAsync(
            switched.Token!
        );
        Assert.Equal(
            UserAuthTokenValidationResultCode.TokenValidationFailed,
            switchedValidation.ResultCode
        );
    }

    private static SecurityOptions ShortWindows() =>
        new()
        {
            AuthTokenTtlSeconds = 300,
            AuthSessionIdleTimeoutSeconds = 600,
            AuthSessionTtlSeconds = 3600,
            RefreshReuseGraceSeconds = 30,
        };

    [Fact]
    public async Task RenewUserAuthTokenAsync_RefusesAPreUpgradeRowWithoutASecretHash()
    {
        var userEntity = await CreateUserAsync();
        var legacyId = Guid.CreateVersion7();
        var now = DateTime.UtcNow;
        await _serviceFactory
            .GetRequiredService<IRepo<AuthTokenEntity>>()
            .CreateAsync(
                new AuthTokenEntity
                {
                    Id = legacyId,
                    UserId = userEntity.Id,
                    DeviceId = TEST_DEVICE_ID,
                    SessionId = legacyId,
                    SessionStartedUtc = now,
                    IssuedUtc = now,
                    ExpiresUtc = now.AddHours(1),
                    RefreshSecretHash = string.Empty,
                    RefreshExpiresUtc = now.AddHours(1),
                }
            );

        var renewResult = await _authenticationProvider.RenewUserAuthTokenAsync(
            new RefreshToken(legacyId, "guessed").ToString()
        );

        Assert.Equal(RenewUserAuthTokenResultCode.TokenValidationFailed, renewResult.ResultCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("0193b8a27c4e7d3a9f1e2b5c8d9e0f1a.secret")]
    public async Task RenewUserAuthTokenAsync_RefusesMalformedOrUnknownTokens(string token)
    {
        var renewResult = await _authenticationProvider.RenewUserAuthTokenAsync(token);

        Assert.Equal(RenewUserAuthTokenResultCode.TokenValidationFailed, renewResult.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_RenewsOneSecondBeforeTheIdleExpiry()
    {
        var (provider, advance) = CreateClockedProvider(ShortWindows());
        var userEntity = await CreateUserAsync();
        var token = await provider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        advance(599);

        var renewResult = await provider.RenewUserAuthTokenAsync(token.RefreshToken!);

        Assert.Equal(RenewUserAuthTokenResultCode.Success, renewResult.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_RefusesAtExactlyTheIdleExpiry()
    {
        var (provider, advance) = CreateClockedProvider(ShortWindows());
        var userEntity = await CreateUserAsync();
        var token = await provider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        advance(600);

        var renewResult = await provider.RenewUserAuthTokenAsync(token.RefreshToken!);

        Assert.Equal(RenewUserAuthTokenResultCode.SessionExpiredError, renewResult.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_RefusesAtExactlyTheSessionLifetime_EvenWhenRecentlyRenewed()
    {
        var (provider, advance) = CreateClockedProvider(ShortWindows());
        var userEntity = await CreateUserAsync();
        var token = await provider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        var refreshToken = token.RefreshToken!;
        for (var elapsed = 0; elapsed < 3000; elapsed += 500)
        {
            advance(500);
            var renewed = await provider.RenewUserAuthTokenAsync(refreshToken);
            Assert.Equal(RenewUserAuthTokenResultCode.Success, renewed.ResultCode);
            refreshToken = renewed.RefreshToken!;
        }
        advance(600);

        var renewResult = await provider.RenewUserAuthTokenAsync(refreshToken);

        Assert.Equal(RenewUserAuthTokenResultCode.SessionExpiredError, renewResult.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_RefreshNeverOutlivesTheSessionLifetime()
    {
        var (provider, advance) = CreateClockedProvider(ShortWindows());
        var userEntity = await CreateUserAsync();
        var token = await provider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        var started = (await TrackedTokenAsync(token.TokenId!.Value)).SessionStartedUtc;
        advance(3300);
        var late = await provider.RenewUserAuthTokenAsync(token.RefreshToken!);

        Assert.Equal(RenewUserAuthTokenResultCode.SessionExpiredError, late.ResultCode);

        var (fresh, freshAdvance) = CreateClockedProvider(ShortWindows());
        var second = await fresh.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, "device-2")
        );
        var refreshToken = second.RefreshToken!;
        for (var i = 0; i < 6; i++)
        {
            freshAdvance(590);
            var renewed = await fresh.RenewUserAuthTokenAsync(refreshToken);
            Assert.Equal(RenewUserAuthTokenResultCode.Success, renewed.ResultCode);
            var row = await TrackedTokenAsync(renewed.TokenId!.Value);
            Assert.True(row.RefreshExpiresUtc <= row.SessionStartedUtc.AddSeconds(3600));
            Assert.True(row.ExpiresUtc <= row.RefreshExpiresUtc);
            refreshToken = renewed.RefreshToken!;
        }
        Assert.NotEqual(default, started);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_ReuseOneSecondInsideTheGrace_KeepsTheSession()
    {
        var (provider, advance) = CreateClockedProvider(ShortWindows());
        var userEntity = await CreateUserAsync();
        var token = await provider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        var renewed = await provider.RenewUserAuthTokenAsync(token.RefreshToken!);
        advance(29);

        var reuse = await provider.RenewUserAuthTokenAsync(token.RefreshToken!);

        Assert.Equal(
            RenewUserAuthTokenResultCode.RefreshTokenAlreadyRotatedError,
            reuse.ResultCode
        );
        var next = await provider.RenewUserAuthTokenAsync(renewed.RefreshToken!);
        Assert.Equal(RenewUserAuthTokenResultCode.Success, next.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_ReuseAtExactlyTheGraceEdge_EndsTheSession()
    {
        var (provider, advance) = CreateClockedProvider(ShortWindows());
        var userEntity = await CreateUserAsync();
        var token = await provider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        var renewed = await provider.RenewUserAuthTokenAsync(token.RefreshToken!);
        advance(30);

        var reuse = await provider.RenewUserAuthTokenAsync(token.RefreshToken!);

        Assert.Equal(RenewUserAuthTokenResultCode.RefreshTokenReusedError, reuse.ResultCode);
        var next = await provider.RenewUserAuthTokenAsync(renewed.RefreshToken!);
        Assert.Equal(RenewUserAuthTokenResultCode.TokenValidationFailed, next.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_ReuseOfAnOlderGeneration_EndsTheSession()
    {
        var (provider, advance) = CreateClockedProvider(ShortWindows());
        var userEntity = await CreateUserAsync();
        var first = await provider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        advance(100);
        var second = await provider.RenewUserAuthTokenAsync(first.RefreshToken!);
        advance(100);
        var third = await provider.RenewUserAuthTokenAsync(second.RefreshToken!);
        advance(100);

        var reuse = await provider.RenewUserAuthTokenAsync(first.RefreshToken!);

        Assert.Equal(RenewUserAuthTokenResultCode.RefreshTokenReusedError, reuse.ResultCode);
        var current = await provider.ValidateUserAuthTokenAsync(third.Token!);
        Assert.Equal(UserAuthTokenValidationResultCode.TokenValidationFailed, current.ResultCode);
    }

    [Fact]
    public async Task ValidateUserAuthTokenAsync_AcceptsOneSecondBeforeAndRefusesAtTheAccessExpiry()
    {
        var (provider, advance) = CreateClockedProvider(ShortWindows());
        var userEntity = await CreateUserAsync();
        var token = await provider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        advance(299);
        var before = await provider.ValidateUserAuthTokenAsync(token.Token!);
        advance(1);
        var at = await provider.ValidateUserAuthTokenAsync(token.Token!);

        Assert.Equal(UserAuthTokenValidationResultCode.Success, before.ResultCode);
        Assert.Equal(UserAuthTokenValidationResultCode.TokenValidationFailed, at.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_ShortenedSessionLifetime_EndsAnExistingSessionAtItsNextRenewal()
    {
        var current = DateTimeOffset.UtcNow;
        var clock = new Mock<TimeProvider>();
        clock.Setup(t => t.GetUtcNow()).Returns(() => current);
        var issuing = CreateAuthenticationProvider(clock.Object, ShortWindows());
        var shortened = CreateAuthenticationProvider(
            clock.Object,
            new SecurityOptions
            {
                AuthTokenTtlSeconds = 300,
                AuthSessionIdleTimeoutSeconds = 600,
                AuthSessionTtlSeconds = 400,
            }
        );
        var userEntity = await CreateUserAsync();
        var token = await issuing.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        current = current.AddSeconds(450);

        var renewResult = await shortened.RenewUserAuthTokenAsync(token.RefreshToken!);

        Assert.Equal(RenewUserAuthTokenResultCode.SessionExpiredError, renewResult.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_ShortenedIdleTimeout_AppliesFromTheNextRenewal()
    {
        var current = DateTimeOffset.UtcNow;
        var clock = new Mock<TimeProvider>();
        clock.Setup(t => t.GetUtcNow()).Returns(() => current);
        var issuing = CreateAuthenticationProvider(clock.Object, ShortWindows());
        var shortened = CreateAuthenticationProvider(
            clock.Object,
            new SecurityOptions
            {
                AuthTokenTtlSeconds = 300,
                AuthSessionIdleTimeoutSeconds = 300,
                AuthSessionTtlSeconds = 3600,
            }
        );
        var userEntity = await CreateUserAsync();
        var token = await issuing.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        current = current.AddSeconds(450);

        var stillIssuedUnderTheOldTimeout = await shortened.RenewUserAuthTokenAsync(
            token.RefreshToken!
        );
        current = current.AddSeconds(301);
        var underTheNewTimeout = await shortened.RenewUserAuthTokenAsync(
            stillIssuedUnderTheOldTimeout.RefreshToken!
        );

        Assert.Equal(
            RenewUserAuthTokenResultCode.Success,
            stillIssuedUnderTheOldTimeout.ResultCode
        );
        Assert.Equal(
            RenewUserAuthTokenResultCode.SessionExpiredError,
            underTheNewTimeout.ResultCode
        );
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_SignedOutSession_IsRefusedWithoutReuseDetection()
    {
        var userEntity = await CreateUserAsync();
        var token = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        await _authenticationProvider.RevokeUserAuthTokenAsync(
            new RevokeUserAuthTokenRequest(
                userEntity.Id,
                token.TokenId!.Value.ToString(),
                TEST_DEVICE_ID,
                null
            )
        );

        var renewResult = await _authenticationProvider.RenewUserAuthTokenAsync(
            token.RefreshToken!
        );

        Assert.Equal(RenewUserAuthTokenResultCode.TokenValidationFailed, renewResult.ResultCode);
    }

    [Fact]
    public async Task RenewUserAuthTokenAsync_UserDeletedMidSession_IsRefused()
    {
        var userEntity = await CreateUserAsync();
        var token = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userEntity.Id, TEST_DEVICE_ID)
        );
        await _serviceFactory.GetRequiredService<IRepo<UserEntity>>().DeleteAsync(userEntity);

        var renewResult = await _authenticationProvider.RenewUserAuthTokenAsync(
            token.RefreshToken!
        );

        Assert.NotEqual(RenewUserAuthTokenResultCode.Success, renewResult.ResultCode);
        Assert.Null(renewResult.Token);
    }
}
