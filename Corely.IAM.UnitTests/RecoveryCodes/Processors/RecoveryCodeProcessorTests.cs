using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Platform.Models;
using Corely.IAM.RecoveryCodes.Entities;
using Corely.IAM.RecoveryCodes.Processors;
using Corely.Security.Hashing.Factories;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.RecoveryCodes.Processors;

public class RecoveryCodeProcessorTests
{
    private readonly ServiceFactory _serviceFactory = new();
    private readonly Mock<TimeProvider> _timeProviderMock = new();
    private readonly IRepo<RecoveryCodeEntity> _repo;
    private readonly Guid _userId = Guid.CreateVersion7();

    public RecoveryCodeProcessorTests()
    {
        _repo = _serviceFactory.GetRequiredService<IRepo<RecoveryCodeEntity>>();
        _timeProviderMock.Setup(x => x.GetUtcNow()).Returns(DateTimeOffset.UtcNow);
    }

    private RecoveryCodeProcessor Processor(SecurityPolicy? policy = null) =>
        new(
            _repo,
            _serviceFactory.GetRequiredService<IHashProviderFactory>(),
            new FixedSecurityPolicyProvider(policy ?? SecurityPolicy.Default),
            _timeProviderMock.Object,
            _serviceFactory.GetRequiredService<ILogger<RecoveryCodeProcessor>>()
        );

    [Fact]
    public async Task Issue_MakesAsManyCodesAsThePolicySays_InTheDisplayFormat()
    {
        var codes = await Processor(SecurityPolicy.Default with { RecoveryCodeCount = 6 })
            .IssueRecoveryCodesAsync(_userId);

        Assert.Equal(6, codes.Length);
        Assert.All(codes, c => Assert.Matches("^[A-Z0-9]{4}-[A-Z0-9]{4}$", c));
        Assert.Equal(6, await _repo.CountAsync(c => c.UserId == _userId));
    }

    [Fact]
    public async Task Issue_ReplacesTheUsersEarlierCodes_AndNoOneElses()
    {
        var otherUser = Guid.CreateVersion7();
        var processor = Processor();
        var old = await processor.IssueRecoveryCodesAsync(_userId);
        await processor.IssueRecoveryCodesAsync(otherUser);

        await processor.IssueRecoveryCodesAsync(_userId);

        Assert.False(await processor.VerifyRecoveryCodeAsync(_userId, old[0]));
        Assert.Equal(
            SecurityPolicy.RECOVERY_CODE_COUNT_DEFAULT,
            await processor.CountRemainingRecoveryCodesAsync(otherUser)
        );
    }

    [Fact]
    public async Task Verify_AcceptsACodeOnce_AndRecordsWhen()
    {
        var expectedUtc = new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);
        _timeProviderMock.Setup(x => x.GetUtcNow()).Returns(expectedUtc);
        var processor = Processor();
        var codes = await processor.IssueRecoveryCodesAsync(_userId);

        Assert.True(await processor.VerifyRecoveryCodeAsync(_userId, codes[0]));
        Assert.False(await processor.VerifyRecoveryCodeAsync(_userId, codes[0]));
        var used = (await _repo.ListAsync(c => c.UserId == _userId)).Single(c => c.UsedUtc != null);
        Assert.Equal(expectedUtc.UtcDateTime, used.UsedUtc);
    }

    [Fact]
    public async Task Verify_IgnoresCaseAndTheDash()
    {
        var processor = Processor();
        var codes = await processor.IssueRecoveryCodesAsync(_userId);

        Assert.True(
            await processor.VerifyRecoveryCodeAsync(
                _userId,
                codes[0].Replace("-", "").ToLowerInvariant()
            )
        );
    }

    [Theory]
    [InlineData("")]
    [InlineData("XXXX-XXXX")]
    public async Task Verify_RefusesAnythingElse(string code)
    {
        var processor = Processor();
        await processor.IssueRecoveryCodesAsync(_userId);

        Assert.False(await processor.VerifyRecoveryCodeAsync(_userId, code));
    }

    [Fact]
    public async Task Verify_RefusesAnotherUsersCode()
    {
        var processor = Processor();
        var codes = await processor.IssueRecoveryCodesAsync(Guid.CreateVersion7());

        Assert.False(await processor.VerifyRecoveryCodeAsync(_userId, codes[0]));
    }

    [Fact]
    public async Task CountRemaining_LeavesOutUsedCodes()
    {
        var processor = Processor();
        var codes = await processor.IssueRecoveryCodesAsync(_userId);
        await processor.VerifyRecoveryCodeAsync(_userId, codes[0]);

        Assert.Equal(
            SecurityPolicy.RECOVERY_CODE_COUNT_DEFAULT - 1,
            await processor.CountRemainingRecoveryCodesAsync(_userId)
        );
    }

    [Fact]
    public async Task Delete_RemovesEveryCodeOfTheUser()
    {
        var processor = Processor();
        await processor.IssueRecoveryCodesAsync(_userId);

        await processor.DeleteRecoveryCodesAsync(_userId);

        Assert.Equal(0, await _repo.CountAsync(c => c.UserId == _userId));
    }
}
