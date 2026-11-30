using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.BasicAuths.Entities;
using Corely.IAM.BasicAuths.Models;
using Corely.IAM.BasicAuths.Processors;
using Corely.IAM.FederatedIdentities.Processors;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Providers;
using Microsoft.Extensions.Options;

namespace Corely.IAM.UnitTests.Security.Providers;

public class ReauthenticationProviderTests
{
    private const int MAX_LOGIN_ATTEMPTS = 3;
    private const int LOCKOUT_COOLDOWN_SECONDS = 900;
    private const string CORRECT_PASSWORD = "correct";

    private readonly ServiceFactory _serviceFactory = new();
    private readonly IRepo<UserEntity> _userRepo;
    private readonly Mock<IBasicAuthProcessor> _basicAuthProcessorMock = new();
    private readonly Mock<ISecondFactorProvider> _secondFactorProviderMock = new();
    private readonly Mock<TimeProvider> _timeProviderMock = new();
    private readonly SecurityOptions _securityOptions = new()
    {
        MaxLoginAttempts = MAX_LOGIN_ATTEMPTS,
        LockoutCooldownSeconds = LOCKOUT_COOLDOWN_SECONDS,
    };
    private readonly DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    private readonly ReauthenticationProvider _provider;
    private bool _hasBasicAuth = true;

    public ReauthenticationProviderTests()
    {
        _userRepo = _serviceFactory.GetRequiredService<IRepo<UserEntity>>();
        _timeProviderMock.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(_now));
        _basicAuthProcessorMock
            .Setup(m => m.VerifyBasicAuthAsync(It.IsAny<VerifyBasicAuthRequest>()))
            .ReturnsAsync(
                (VerifyBasicAuthRequest r) =>
                    _hasBasicAuth
                        ? new VerifyBasicAuthResult(
                            VerifyBasicAuthResultCode.Success,
                            string.Empty,
                            r.Password == CORRECT_PASSWORD
                        )
                        : new VerifyBasicAuthResult(
                            VerifyBasicAuthResultCode.UserNotFoundError,
                            string.Empty,
                            false
                        )
            );

        _provider = new ReauthenticationProvider(
            _userRepo,
            _basicAuthProcessorMock.Object,
            _secondFactorProviderMock.Object,
            FixedSecurityPolicyProvider.From(_securityOptions),
            _timeProviderMock.Object,
            _serviceFactory.GetRequiredService<IReadonlyRepo<BasicAuthEntity>>(),
            _serviceFactory.GetRequiredService<IReadonlyRepo<AuthTokenEntity>>(),
            new Mock<IFederatedIdentityProcessor>().Object,
            new Mock<IUserContextProvider>().Object
        );
    }

    private async Task<UserEntity> CreateUserAsync(
        int failedLogins = 0,
        DateTime? lockedUtc = null
    ) =>
        await _userRepo.CreateAsync(
            new UserEntity
            {
                Id = Guid.CreateVersion7(),
                Username = Guid.NewGuid().ToString(),
                Email = $"{Guid.NewGuid()}@test.com",
                FailedLoginsSinceLastSuccess = failedLogins,
                LockedUtc = lockedUtc,
                Accounts = [],
                Groups = [],
                Roles = [],
            }
        );

    private async Task<UserEntity> ReloadAsync(Guid userId) =>
        (await _userRepo.GetAsync(u => u.Id == userId))!;

    [Fact]
    public async Task VerifyCurrentPassword_Succeeds_WhenPasswordIsCorrect()
    {
        var user = await CreateUserAsync();

        var result = await _provider.VerifyCurrentPasswordAsync(user.Id, CORRECT_PASSWORD);

        Assert.Equal(ReauthenticationResultCode.Success, result.ResultCode);
        Assert.Equal(0, (await ReloadAsync(user.Id)).FailedLoginsSinceLastSuccess);
    }

    [Fact]
    public async Task VerifyCurrentPassword_CountsAFailedLogin_WhenPasswordIsWrong()
    {
        var user = await CreateUserAsync();

        var result = await _provider.VerifyCurrentPasswordAsync(user.Id, "wrong");

        Assert.Equal(ReauthenticationResultCode.InvalidCurrentPasswordError, result.ResultCode);
        var reloaded = await ReloadAsync(user.Id);
        Assert.Equal(1, reloaded.FailedLoginsSinceLastSuccess);
        Assert.Equal(1, reloaded.TotalFailedLogins);
        Assert.Equal(_now, reloaded.LastFailedLoginUtc);
        Assert.Null(reloaded.LockedUtc);
    }

    [Fact]
    public async Task VerifyCurrentPassword_LocksTheUser_WhenFailuresReachTheLimit()
    {
        var user = await CreateUserAsync(failedLogins: MAX_LOGIN_ATTEMPTS - 1);

        await _provider.VerifyCurrentPasswordAsync(user.Id, "wrong");

        Assert.Equal(_now, (await ReloadAsync(user.Id)).LockedUtc);
    }

    [Fact]
    public async Task VerifyCurrentPassword_RefusesWithoutChecking_WhileLockedOut()
    {
        var user = await CreateUserAsync(MAX_LOGIN_ATTEMPTS, _now.AddSeconds(-1));

        var result = await _provider.VerifyCurrentPasswordAsync(user.Id, CORRECT_PASSWORD);

        Assert.Equal(ReauthenticationResultCode.UserLockedError, result.ResultCode);
        _basicAuthProcessorMock.Verify(
            m => m.VerifyBasicAuthAsync(It.IsAny<VerifyBasicAuthRequest>()),
            Times.Never
        );
    }

    [Fact]
    public async Task VerifyCurrentPassword_StartsCountingAgain_AfterTheLockoutExpires()
    {
        var user = await CreateUserAsync(
            MAX_LOGIN_ATTEMPTS,
            _now.AddSeconds(-LOCKOUT_COOLDOWN_SECONDS - 1)
        );

        var result = await _provider.VerifyCurrentPasswordAsync(user.Id, "wrong");

        Assert.Equal(ReauthenticationResultCode.InvalidCurrentPasswordError, result.ResultCode);
        var reloaded = await ReloadAsync(user.Id);
        Assert.Equal(1, reloaded.FailedLoginsSinceLastSuccess);
        Assert.Null(reloaded.LockedUtc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task VerifyCurrentPassword_RefusesWithoutCounting_WhenPasswordMissing(
        string? currentPassword
    )
    {
        var user = await CreateUserAsync();

        var result = await _provider.VerifyCurrentPasswordAsync(user.Id, currentPassword);

        Assert.Equal(ReauthenticationResultCode.InvalidCurrentPasswordError, result.ResultCode);
        Assert.Equal(0, (await ReloadAsync(user.Id)).FailedLoginsSinceLastSuccess);
    }

    [Fact]
    public async Task VerifyCurrentPassword_ReportsNoPassword_WithoutCounting()
    {
        _hasBasicAuth = false;
        var user = await CreateUserAsync();

        var result = await _provider.VerifyCurrentPasswordAsync(user.Id, "anything");

        Assert.Equal(ReauthenticationResultCode.BasicAuthNotFoundError, result.ResultCode);
        Assert.Equal(0, (await ReloadAsync(user.Id)).FailedLoginsSinceLastSuccess);
    }

    [Fact]
    public async Task VerifySecondFactor_Succeeds_WhenTheUserHasNoSecondFactor()
    {
        SetupFactors(SecondFactors.None);

        var result = await _provider.VerifySecondFactorAsync(
            Guid.CreateVersion7(),
            new SecondFactorProof(null, null)
        );

        Assert.Equal(ReauthenticationResultCode.Success, result.ResultCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task VerifySecondFactor_RequiresProof_WhenTheUserHasASecondFactor(string? code)
    {
        SetupFactors(new SecondFactors(true, false, null));

        var result = await _provider.VerifySecondFactorAsync(
            Guid.CreateVersion7(),
            new SecondFactorProof(code, null)
        );

        Assert.Equal(ReauthenticationResultCode.SecondFactorRequiredError, result.ResultCode);
    }

    [Theory]
    [InlineData(true, ReauthenticationResultCode.Success)]
    [InlineData(false, ReauthenticationResultCode.InvalidSecondFactorError)]
    public async Task VerifySecondFactor_ChecksTheCode(bool valid, Enum expected)
    {
        SetupFactors(new SecondFactors(true, false, null));
        _secondFactorProviderMock
            .Setup(m => m.VerifyCodeAsync(It.IsAny<Guid>(), "123456"))
            .ReturnsAsync(valid);

        var result = await _provider.VerifySecondFactorAsync(
            Guid.CreateVersion7(),
            new SecondFactorProof("123456", null)
        );

        Assert.Equal((ReauthenticationResultCode)expected, result.ResultCode);
    }

    [Theory]
    [InlineData(true, ReauthenticationResultCode.Success)]
    [InlineData(false, ReauthenticationResultCode.InvalidSecondFactorError)]
    public async Task VerifySecondFactor_ChecksThePasskeyForReauthentication(
        bool valid,
        Enum expected
    )
    {
        var userId = Guid.CreateVersion7();
        var assertion = new PasskeyAssertion("id", "data", "client", "signature", null);
        SetupFactors(new SecondFactors(false, true, null));
        _secondFactorProviderMock
            .Setup(m =>
                m.VerifyPasskeyAsync(
                    userId,
                    assertion,
                    PasskeyChallengePurpose.Reauthenticate,
                    null
                )
            )
            .ReturnsAsync(valid);

        var result = await _provider.VerifySecondFactorAsync(
            userId,
            new SecondFactorProof("ignored", assertion)
        );

        Assert.Equal((ReauthenticationResultCode)expected, result.ResultCode);
        _secondFactorProviderMock.Verify(
            m => m.VerifyCodeAsync(It.IsAny<Guid>(), It.IsAny<string>()),
            Times.Never
        );
    }

    private void SetupFactors(SecondFactors factors) =>
        _secondFactorProviderMock
            .Setup(m => m.GetSecondFactorsAsync(It.IsAny<Guid>()))
            .ReturnsAsync(factors);
}
