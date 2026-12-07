using System.Linq.Expressions;
using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.TotpAuths.Entities;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.TotpAuths.Processors;
using Corely.IAM.TotpAuths.Providers;
using Corely.Security.Encryption.Factories;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.TotpAuths.Processors;

public class TotpAuthProcessorTests
{
    private const int PERIOD_SECONDS = 30;

    private static readonly SecurityPolicy _policy = SecurityPolicy.Default;

    private readonly ServiceFactory _serviceFactory = new();
    private readonly Mock<TimeProvider> _time = new();
    private readonly TotpAuthProcessor _processor;
    private readonly ITotpProvider _totpProvider;
    private DateTimeOffset _now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public TotpAuthProcessorTests()
    {
        _time.Setup(t => t.GetUtcNow()).Returns(() => _now);
        _totpProvider = new TotpProvider(_time.Object);
        _processor = Processor(_serviceFactory.GetRequiredService<IRepo<TotpAuthEntity>>());
    }

    private TotpAuthProcessor Processor(IRepo<TotpAuthEntity> repo) =>
        new(
            repo,
            _totpProvider,
            _serviceFactory.GetRequiredService<ISecurityConfigurationProvider>(),
            _serviceFactory.GetRequiredService<ISymmetricEncryptionProviderFactory>(),
            new FixedSecurityPolicyProvider(_policy),
            _time.Object,
            _serviceFactory.GetRequiredService<ILogger<TotpAuthProcessor>>()
        );

    private void NextStep() => _now = _now.AddSeconds(PERIOD_SECONDS);

    private async Task<string> EnableAndConfirmTotpAsync(Guid userId)
    {
        var enableResult = await _processor.EnableTotpAsync(userId, "TestIssuer", "user@test.com");
        var code = _totpProvider.GenerateCode(enableResult.Secret!);
        await _processor.ConfirmTotpAsync(userId, code);
        NextStep();
        return enableResult.Secret!;
    }

    [Fact]
    public async Task EnableTotpAsync_ReturnsTheSecretAndNoCodes_WhenNoExistingTotpAuth()
    {
        var result = await _processor.EnableTotpAsync(
            Guid.CreateVersion7(),
            "TestIssuer",
            "user@test.com"
        );

        Assert.Equal(EnableTotpResultCode.Success, result.ResultCode);
        Assert.NotNull(result.Secret);
        Assert.NotNull(result.SetupUri);
        Assert.Null(result.RecoveryCodes);
    }

    [Fact]
    public async Task EnableTotpAsync_ReturnsAlreadyEnabledError_WhenTotpIsAlreadyEnabled()
    {
        var userId = Guid.CreateVersion7();
        await EnableAndConfirmTotpAsync(userId);

        var result = await _processor.EnableTotpAsync(userId, "TestIssuer", "user@test.com");

        Assert.Equal(EnableTotpResultCode.AlreadyEnabledError, result.ResultCode);
        Assert.Null(result.Secret);
    }

    [Fact]
    public async Task EnableTotpAsync_UpdatesExistingEntity_WhenNotYetEnabled()
    {
        var userId = Guid.CreateVersion7();
        await _processor.EnableTotpAsync(userId, "TestIssuer", "user@test.com");

        var secondResult = await _processor.EnableTotpAsync(userId, "TestIssuer", "user@test.com");

        Assert.Equal(EnableTotpResultCode.Success, secondResult.ResultCode);
        Assert.NotNull(secondResult.Secret);
    }

    [Fact]
    public async Task ConfirmTotpAsync_ReturnsSuccess_WhenCodeIsValid()
    {
        var userId = Guid.CreateVersion7();
        var enableResult = await _processor.EnableTotpAsync(userId, "TestIssuer", "user@test.com");
        var validCode = _totpProvider.GenerateCode(enableResult.Secret!);

        var result = await _processor.ConfirmTotpAsync(userId, validCode);

        Assert.Equal(ConfirmTotpResultCode.Success, result.ResultCode);
    }

    [Fact]
    public async Task ConfirmTotpAsync_ReturnsNotFoundError_WhenNoTotpSetup()
    {
        var result = await _processor.ConfirmTotpAsync(Guid.CreateVersion7(), "123456");

        Assert.Equal(ConfirmTotpResultCode.NotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task ConfirmTotpAsync_ReturnsAlreadyEnabledError_WhenAlreadyEnabled()
    {
        var userId = Guid.CreateVersion7();
        var secret = await EnableAndConfirmTotpAsync(userId);
        var code = _totpProvider.GenerateCode(secret);

        var result = await _processor.ConfirmTotpAsync(userId, code);

        Assert.Equal(ConfirmTotpResultCode.AlreadyEnabledError, result.ResultCode);
    }

    [Fact]
    public async Task ConfirmTotpAsync_ReturnsInvalidCodeError_WhenCodeIsInvalid()
    {
        var userId = Guid.CreateVersion7();
        await _processor.EnableTotpAsync(userId, "TestIssuer", "user@test.com");

        var result = await _processor.ConfirmTotpAsync(userId, "000000");

        Assert.Equal(ConfirmTotpResultCode.InvalidCodeError, result.ResultCode);
    }

    [Fact]
    public async Task DisableTotpAsync_ReturnsSuccess_WhenCodeIsValid()
    {
        var userId = Guid.CreateVersion7();
        var secret = await EnableAndConfirmTotpAsync(userId);
        var validCode = _totpProvider.GenerateCode(secret);

        var result = await _processor.DisableTotpAsync(userId, validCode);

        Assert.Equal(DisableTotpResultCode.Success, result.ResultCode);
    }

    [Fact]
    public async Task DisableTotpAsync_ReturnsNotFoundError_WhenTotpNotEnabled()
    {
        var result = await _processor.DisableTotpAsync(Guid.CreateVersion7(), "123456");

        Assert.Equal(DisableTotpResultCode.NotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task DisableTotpAsync_ReturnsNotFoundError_WhenTotpExistsButNotEnabled()
    {
        var userId = Guid.CreateVersion7();
        await _processor.EnableTotpAsync(userId, "TestIssuer", "user@test.com");

        var result = await _processor.DisableTotpAsync(userId, "123456");

        Assert.Equal(DisableTotpResultCode.NotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task DisableTotpAsync_ReturnsInvalidCodeError_WhenCodeIsInvalid()
    {
        var userId = Guid.CreateVersion7();
        await EnableAndConfirmTotpAsync(userId);

        var result = await _processor.DisableTotpAsync(userId, "000000");

        Assert.Equal(DisableTotpResultCode.InvalidCodeError, result.ResultCode);
    }

    [Fact]
    public async Task VerifyTotpCodeAsync_AcceptsTheCurrentCode()
    {
        var userId = Guid.CreateVersion7();
        var secret = await EnableAndConfirmTotpAsync(userId);

        Assert.True(
            await _processor.VerifyTotpCodeAsync(userId, _totpProvider.GenerateCode(secret))
        );
    }

    [Fact]
    public async Task VerifyTotpCodeAsync_RefusesAWrongCode()
    {
        var userId = Guid.CreateVersion7();
        await EnableAndConfirmTotpAsync(userId);

        Assert.False(await _processor.VerifyTotpCodeAsync(userId, "XXXX-XXXX"));
    }

    [Fact]
    public async Task VerifyTotpCodeAsync_RefusesEveryCode_UntilConfirmed()
    {
        var userId = Guid.CreateVersion7();
        var enableResult = await _processor.EnableTotpAsync(userId, "TestIssuer", "user@test.com");

        Assert.False(
            await _processor.VerifyTotpCodeAsync(
                userId,
                _totpProvider.GenerateCode(enableResult.Secret!)
            )
        );
    }

    [Fact]
    public async Task VerifyTotpCodeAsync_RefusesACodeItAlreadyAccepted()
    {
        var userId = Guid.CreateVersion7();
        var secret = await EnableAndConfirmTotpAsync(userId);
        var code = _totpProvider.GenerateCode(secret);

        Assert.True(await _processor.VerifyTotpCodeAsync(userId, code));
        Assert.False(await _processor.VerifyTotpCodeAsync(userId, code));
    }

    [Fact]
    public async Task VerifyTotpCodeAsync_RefusesTheCodeThatConfirmedSetup()
    {
        var userId = Guid.CreateVersion7();
        var enableResult = await _processor.EnableTotpAsync(userId, "TestIssuer", "user@test.com");
        var code = _totpProvider.GenerateCode(enableResult.Secret!);
        await _processor.ConfirmTotpAsync(userId, code);

        Assert.False(await _processor.VerifyTotpCodeAsync(userId, code));
    }

    [Fact]
    public async Task VerifyTotpCodeAsync_RefusesAnEarlierCode_AfterALaterOneWasAccepted()
    {
        var userId = Guid.CreateVersion7();
        var secret = await EnableAndConfirmTotpAsync(userId);
        var earlier = _totpProvider.GenerateCode(secret);
        NextStep();
        var later = _totpProvider.GenerateCode(secret);

        Assert.True(await _processor.VerifyTotpCodeAsync(userId, later));
        Assert.False(await _processor.VerifyTotpCodeAsync(userId, earlier));
    }

    [Fact]
    public async Task WrongCodes_BlockEveryCode_UntilTheLockoutCooldownPasses()
    {
        var userId = Guid.CreateVersion7();
        var secret = await EnableAndConfirmTotpAsync(userId);
        for (var i = 0; i < _policy.MaxLoginAttempts; i++)
            Assert.False(await _processor.VerifyTotpCodeAsync(userId, "000000"));
        NextStep();

        Assert.False(
            await _processor.VerifyTotpCodeAsync(userId, _totpProvider.GenerateCode(secret))
        );

        _now = _now.AddSeconds(_policy.LockoutCooldownSeconds);
        Assert.True(
            await _processor.VerifyTotpCodeAsync(userId, _totpProvider.GenerateCode(secret))
        );
    }

    [Fact]
    public async Task WrongCodesToDisable_CountTowardTheSameLimit()
    {
        var userId = Guid.CreateVersion7();
        var secret = await EnableAndConfirmTotpAsync(userId);
        for (var i = 0; i < _policy.MaxLoginAttempts; i++)
            await _processor.DisableTotpAsync(userId, "000000");
        NextStep();

        var result = await _processor.DisableTotpAsync(userId, _totpProvider.GenerateCode(secret));

        Assert.Equal(DisableTotpResultCode.InvalidCodeError, result.ResultCode);
    }

    [Fact]
    public async Task WrongCodesToConfirm_CountTowardTheSameLimit()
    {
        var userId = Guid.CreateVersion7();
        var enableResult = await _processor.EnableTotpAsync(userId, "TestIssuer", "user@test.com");
        for (var i = 0; i < _policy.MaxLoginAttempts; i++)
            await _processor.ConfirmTotpAsync(userId, "000000");

        var result = await _processor.ConfirmTotpAsync(
            userId,
            _totpProvider.GenerateCode(enableResult.Secret!)
        );

        Assert.Equal(ConfirmTotpResultCode.InvalidCodeError, result.ResultCode);
    }

    [Fact]
    public async Task ARequestThatReadTheRowBeforeTheLock_IsStillRefused()
    {
        var userId = Guid.CreateVersion7();
        var secret = await EnableAndConfirmTotpAsync(userId);
        var repo = _serviceFactory.GetRequiredService<IRepo<TotpAuthEntity>>();
        var stored = (await repo.GetAsync(t => t.UserId == userId))!;
        var readBeforeTheLock = new TotpAuthEntity
        {
            Id = stored.Id,
            UserId = stored.UserId,
            EncryptedSecret = stored.EncryptedSecret,
            IsEnabled = true,
            LastUsedTimeStep = stored.LastUsedTimeStep,
        };
        for (var i = 0; i < _policy.MaxLoginAttempts; i++)
            await _processor.VerifyTotpCodeAsync(userId, "000000");
        NextStep();

        var stale = new Mock<IRepo<TotpAuthEntity>>();
        stale
            .Setup(r =>
                r.GetAsync(
                    It.IsAny<Expression<Func<TotpAuthEntity, bool>>>(),
                    It.IsAny<Func<
                        IQueryable<TotpAuthEntity>,
                        IOrderedQueryable<TotpAuthEntity>
                    >?>(),
                    It.IsAny<Func<IQueryable<TotpAuthEntity>, IQueryable<TotpAuthEntity>>?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(readBeforeTheLock);
        stale
            .Setup(r =>
                r.ExecuteUpdateAsync(
                    It.IsAny<Expression<Func<TotpAuthEntity, bool>>>(),
                    It.IsAny<Action<IUpdateSetters<TotpAuthEntity>>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (
                    Expression<Func<TotpAuthEntity, bool>> query,
                    Action<IUpdateSetters<TotpAuthEntity>> set,
                    CancellationToken token
                ) => repo.ExecuteUpdateAsync(query, set, token)
            );

        Assert.False(
            await Processor(stale.Object)
                .VerifyTotpCodeAsync(userId, _totpProvider.GenerateCode(secret))
        );
    }

    [Fact]
    public async Task ARightCode_ClearsTheWrongOnesBeforeIt()
    {
        var userId = Guid.CreateVersion7();
        var secret = await EnableAndConfirmTotpAsync(userId);
        for (var i = 0; i < _policy.MaxLoginAttempts - 1; i++)
            await _processor.VerifyTotpCodeAsync(userId, "000000");
        Assert.True(
            await _processor.VerifyTotpCodeAsync(userId, _totpProvider.GenerateCode(secret))
        );
        NextStep();

        Assert.False(await _processor.VerifyTotpCodeAsync(userId, "000000"));
        Assert.True(
            await _processor.VerifyTotpCodeAsync(userId, _totpProvider.GenerateCode(secret))
        );
    }

    [Fact]
    public async Task IsTotpEnabledAsync_ReturnsTrue_WhenEnabled()
    {
        var userId = Guid.CreateVersion7();
        await EnableAndConfirmTotpAsync(userId);

        Assert.True(await _processor.IsTotpEnabledAsync(userId));
    }

    [Fact]
    public async Task IsTotpEnabledAsync_ReturnsFalse_WhenNotEnabled()
    {
        var userId = Guid.CreateVersion7();
        await _processor.EnableTotpAsync(userId, "TestIssuer", "user@test.com");

        Assert.False(await _processor.IsTotpEnabledAsync(userId));
    }

    [Fact]
    public async Task IsTotpEnabledAsync_ReturnsFalse_WhenNoTotpAuthExists()
    {
        Assert.False(await _processor.IsTotpEnabledAsync(Guid.CreateVersion7()));
    }
}
