using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Processors;
using Corely.IAM.RecoveryCodes.Processors;
using Corely.IAM.Security.Providers;
using Corely.IAM.TotpAuths.Processors;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Enums;

namespace Corely.IAM.UnitTests.Security.Providers;

public class SecondFactorProviderTests
{
    private readonly ServiceFactory _serviceFactory = new();
    private readonly Mock<ITotpAuthProcessor> _totp = new();
    private readonly Mock<IPasskeyProcessor> _passkeys = new();
    private readonly Mock<IRecoveryCodeProcessor> _recoveryCodes = new();
    private readonly IRepo<UserEntity> _userRepo;
    private readonly SecondFactorProvider _provider;
    private UserEntity _user = null!;

    public SecondFactorProviderTests()
    {
        _userRepo = _serviceFactory.GetRequiredService<IRepo<UserEntity>>();
        _provider = new SecondFactorProvider(
            _totp.Object,
            _passkeys.Object,
            _recoveryCodes.Object,
            _userRepo
        );
    }

    private async Task CreateUserAsync(SecondFactor? preferred = null) =>
        _user = await _userRepo.CreateAsync(
            new UserEntity
            {
                Id = Guid.CreateVersion7(),
                Username = $"user-{Guid.NewGuid():N}",
                Email = $"{Guid.NewGuid():N}@example.com",
                PreferredSecondFactor = preferred,
                Accounts = [],
                Groups = [],
                Roles = [],
            }
        );

    private void Has(bool totp, int passkeys)
    {
        _totp.Setup(x => x.IsTotpEnabledAsync(_user.Id)).ReturnsAsync(totp);
        _passkeys.Setup(x => x.CountPasskeysAsync(_user.Id)).ReturnsAsync(passkeys);
    }

    [Fact]
    public async Task GetSecondFactors_ReportsEachKind_AndThePreference()
    {
        await CreateUserAsync(SecondFactor.Totp);
        Has(true, 2);

        Assert.Equal(
            new SecondFactors(true, true, SecondFactor.Totp),
            await _provider.GetSecondFactorsAsync(_user.Id)
        );
    }

    [Fact]
    public async Task GetSecondFactors_IsNone_WithoutAnyFactor()
    {
        await CreateUserAsync(SecondFactor.Totp);
        Has(false, 0);

        Assert.Equal(SecondFactors.None, await _provider.GetSecondFactorsAsync(_user.Id));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public async Task VerifyCode_AcceptsATotpCodeOrARecoveryCode(
        bool totp,
        bool recovery,
        bool expected
    )
    {
        await CreateUserAsync();
        _totp.Setup(x => x.VerifyTotpCodeAsync(_user.Id, "123456")).ReturnsAsync(totp);
        _recoveryCodes
            .Setup(x => x.VerifyRecoveryCodeAsync(_user.Id, "123456"))
            .ReturnsAsync(recovery);

        Assert.Equal(expected, await _provider.VerifyCodeAsync(_user.Id, "123456"));
    }

    [Fact]
    public async Task VerifyCode_SpendsNoRecoveryCode_WhenTheTotpCodeWorks()
    {
        await CreateUserAsync();
        _totp.Setup(x => x.VerifyTotpCodeAsync(_user.Id, "123456")).ReturnsAsync(true);

        await _provider.VerifyCodeAsync(_user.Id, "123456");

        _recoveryCodes.Verify(
            x => x.VerifyRecoveryCodeAsync(It.IsAny<Guid>(), It.IsAny<string>()),
            Times.Never
        );
    }

    [Fact]
    public async Task VerifyCode_RefusesABlankCode()
    {
        await CreateUserAsync();

        Assert.False(await _provider.VerifyCodeAsync(_user.Id, " "));
        _totp.VerifyNoOtherCalls();
        _recoveryCodes.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task VerifyPasskey_PassesThePurposeAndChallenge()
    {
        await CreateUserAsync();
        var assertion = new PasskeyAssertion("id", "data", "client", "signature", null);
        var mfaChallengeId = Guid.CreateVersion7();
        _passkeys
            .Setup(x =>
                x.VerifyPasskeyAsync(
                    _user.Id,
                    assertion,
                    PasskeyChallengePurpose.SignIn,
                    mfaChallengeId
                )
            )
            .ReturnsAsync(true);

        Assert.True(
            await _provider.VerifyPasskeyAsync(
                _user.Id,
                assertion,
                PasskeyChallengePurpose.SignIn,
                mfaChallengeId
            )
        );
    }

    [Fact]
    public async Task IssueRecoveryCodesIfFirst_IssuesOnlyForTheFirstFactor()
    {
        await CreateUserAsync();
        _recoveryCodes.Setup(x => x.IssueRecoveryCodesAsync(_user.Id)).ReturnsAsync(["A"]);

        Assert.Equal(
            ["A"],
            await _provider.IssueRecoveryCodesIfFirstAsync(_user.Id, SecondFactors.None)
        );
        Assert.Null(
            await _provider.IssueRecoveryCodesIfFirstAsync(
                _user.Id,
                new SecondFactors(true, false, null)
            )
        );
        _recoveryCodes.Verify(x => x.IssueRecoveryCodesAsync(_user.Id), Times.Once);
    }

    [Fact]
    public async Task SettleAfterRemoval_DeletesTheCodes_AndThePreference_WhenNoFactorRemains()
    {
        await CreateUserAsync(SecondFactor.Passkey);
        Has(false, 0);

        await _provider.SettleAfterRemovalAsync(_user.Id);

        _recoveryCodes.Verify(x => x.DeleteRecoveryCodesAsync(_user.Id), Times.Once);
        Assert.Null((await _userRepo.GetAsync(u => u.Id == _user.Id))!.PreferredSecondFactor);
    }

    [Fact]
    public async Task SettleAfterRemoval_KeepsTheCodes_ButClearsThePreference_WhenOneKindRemains()
    {
        await CreateUserAsync(SecondFactor.Passkey);
        Has(true, 0);

        await _provider.SettleAfterRemovalAsync(_user.Id);

        _recoveryCodes.Verify(x => x.DeleteRecoveryCodesAsync(It.IsAny<Guid>()), Times.Never);
        Assert.Null((await _userRepo.GetAsync(u => u.Id == _user.Id))!.PreferredSecondFactor);
    }

    [Fact]
    public async Task SettleAfterRemoval_KeepsEverything_WhenBothKindsRemain()
    {
        await CreateUserAsync(SecondFactor.Totp);
        Has(true, 1);

        await _provider.SettleAfterRemovalAsync(_user.Id);

        Assert.Equal(
            SecondFactor.Totp,
            (await _userRepo.GetAsync(u => u.Id == _user.Id))!.PreferredSecondFactor
        );
    }
}
