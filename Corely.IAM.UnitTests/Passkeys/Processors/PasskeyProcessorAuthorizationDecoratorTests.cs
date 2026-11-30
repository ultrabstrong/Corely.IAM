using Corely.IAM.Models;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Processors;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.UnitTests.Passkeys.Processors;

public class PasskeyProcessorAuthorizationDecoratorTests
{
    private readonly Mock<IPasskeyProcessor> _mockInnerProcessor = new();
    private readonly Mock<IAuthorizationProvider> _mockAuthorizationProvider = new();
    private readonly PasskeyProcessorAuthorizationDecorator _decorator;
    private readonly Guid _userId = Guid.CreateVersion7();

    public PasskeyProcessorAuthorizationDecoratorTests()
    {
        _decorator = new PasskeyProcessorAuthorizationDecorator(
            _mockInnerProcessor.Object,
            _mockAuthorizationProvider.Object
        );
    }

    private void Authorize(bool authorized) =>
        _mockAuthorizationProvider
            .Setup(x => x.IsAuthorizedForOwnUser(_userId, It.IsAny<bool>()))
            .Returns(authorized);

    [Fact]
    public async Task OwnUserMethods_Delegate_WhenAuthorizedForOwnUser()
    {
        Authorize(true);
        var request = new RegisterPasskeyRequest(Name: "Laptop", Attestation: null!);
        var update = new UpdatePasskeyRequest(Guid.CreateVersion7(), "Phone");
        var passkeyId = Guid.CreateVersion7();

        await _decorator.StartPasskeyRegistrationAsync(_userId);
        await _decorator.RegisterPasskeyAsync(_userId, request);
        await _decorator.ListPasskeysAsync(_userId);
        await _decorator.ModifyPasskeyAsync(_userId, update);
        await _decorator.DeregisterPasskeyAsync(_userId, passkeyId);

        _mockInnerProcessor.Verify(x => x.StartPasskeyRegistrationAsync(_userId), Times.Once);
        _mockInnerProcessor.Verify(x => x.RegisterPasskeyAsync(_userId, request), Times.Once);
        _mockInnerProcessor.Verify(x => x.ListPasskeysAsync(_userId), Times.Once);
        _mockInnerProcessor.Verify(x => x.ModifyPasskeyAsync(_userId, update), Times.Once);
        _mockInnerProcessor.Verify(x => x.DeregisterPasskeyAsync(_userId, passkeyId), Times.Once);
    }

    [Fact]
    public async Task OwnUserMethods_ReturnUnauthorized_ForAnotherUser()
    {
        Authorize(false);

        Assert.Equal(
            StartPasskeyRegistrationResultCode.UnauthorizedError,
            (await _decorator.StartPasskeyRegistrationAsync(_userId)).ResultCode
        );
        Assert.Equal(
            RegisterPasskeyResultCode.UnauthorizedError,
            (
                await _decorator.RegisterPasskeyAsync(
                    _userId,
                    new RegisterPasskeyRequest(Name: "x", Attestation: null!)
                )
            ).ResultCode
        );
        Assert.Equal(
            RetrieveResultCode.UnauthorizedError,
            (await _decorator.ListPasskeysAsync(_userId)).ResultCode
        );
        Assert.Equal(
            ModifyResultCode.UnauthorizedError,
            (
                await _decorator.ModifyPasskeyAsync(
                    _userId,
                    new UpdatePasskeyRequest(Guid.CreateVersion7(), "x")
                )
            ).ResultCode
        );
        Assert.Equal(
            DeregisterPasskeyResultCode.UnauthorizedError,
            (await _decorator.DeregisterPasskeyAsync(_userId, Guid.CreateVersion7())).ResultCode
        );
        _mockInnerProcessor.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task VerificationMethods_BypassAuthorization_AndDelegate()
    {
        var assertion = new PasskeyAssertion("id", "data", "client", "signature", null);
        var mfaChallengeId = Guid.CreateVersion7();
        _mockInnerProcessor
            .Setup(x =>
                x.VerifyPasskeyAsync(
                    _userId,
                    assertion,
                    PasskeyChallengePurpose.SignIn,
                    mfaChallengeId
                )
            )
            .ReturnsAsync(true);

        await _decorator.StartPasskeyVerificationAsync(
            _userId,
            PasskeyChallengePurpose.SignIn,
            mfaChallengeId
        );
        var verified = await _decorator.VerifyPasskeyAsync(
            _userId,
            assertion,
            PasskeyChallengePurpose.SignIn,
            mfaChallengeId
        );
        await _decorator.CountPasskeysAsync(_userId);
        await _decorator.CountPasskeyOnlyUsersAsync();

        Assert.True(verified);
        _mockInnerProcessor.Verify(
            x =>
                x.StartPasskeyVerificationAsync(
                    _userId,
                    PasskeyChallengePurpose.SignIn,
                    mfaChallengeId
                ),
            Times.Once
        );
        _mockInnerProcessor.Verify(x => x.CountPasskeysAsync(_userId), Times.Once);
        _mockInnerProcessor.Verify(x => x.CountPasskeyOnlyUsersAsync(), Times.Once);
        _mockAuthorizationProvider.Verify(
            x => x.IsAuthorizedForOwnUser(It.IsAny<Guid>(), It.IsAny<bool>()),
            Times.Never
        );
    }

    [Fact]
    public void Constructor_ThrowsOnNullInnerProcessor() =>
        Assert.Throws<ArgumentNullException>(() =>
            new PasskeyProcessorAuthorizationDecorator(null!, _mockAuthorizationProvider.Object)
        );
}
