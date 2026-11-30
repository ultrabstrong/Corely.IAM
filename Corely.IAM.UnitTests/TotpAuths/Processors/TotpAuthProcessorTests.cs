using Corely.DataAccess.Interfaces.Repos;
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
    private readonly ServiceFactory _serviceFactory = new();
    private readonly TotpAuthProcessor _processor;
    private readonly ITotpProvider _totpProvider;

    public TotpAuthProcessorTests()
    {
        _totpProvider = _serviceFactory.GetRequiredService<ITotpProvider>();
        _processor = new TotpAuthProcessor(
            _serviceFactory.GetRequiredService<IRepo<TotpAuthEntity>>(),
            _totpProvider,
            _serviceFactory.GetRequiredService<ISecurityConfigurationProvider>(),
            _serviceFactory.GetRequiredService<ISymmetricEncryptionProviderFactory>(),
            _serviceFactory.GetRequiredService<ILogger<TotpAuthProcessor>>()
        );
    }

    private async Task<string> EnableAndConfirmTotpAsync(Guid userId)
    {
        var enableResult = await _processor.EnableTotpAsync(userId, "TestIssuer", "user@test.com");
        var code = _totpProvider.GenerateCode(enableResult.Secret!);
        await _processor.ConfirmTotpAsync(userId, code);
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
