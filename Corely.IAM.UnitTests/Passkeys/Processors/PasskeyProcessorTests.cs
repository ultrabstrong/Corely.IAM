using System.Linq.Expressions;
using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Entities;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Processors;
using Corely.IAM.Passkeys.Providers;
using Corely.IAM.Platform.Models;
using Corely.IAM.TotpAuths.Entities;
using Corely.IAM.Users.Entities;
using Corely.IAM.Validators;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.Passkeys.Processors;

public class PasskeyProcessorTests : IDisposable
{
    private readonly ServiceFactory _serviceFactory = new();
    private readonly Mock<TimeProvider> _time = new();
    private readonly FakeAuthenticator _authenticator = FakeAuthenticator.Es256();
    private readonly IRepo<PasskeyEntity> _passkeyRepo;
    private readonly IRepo<PasskeyChallengeEntity> _challengeRepo;
    private readonly IRepo<UserEntity> _userRepo;
    private DateTimeOffset _now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private UserEntity _user = null!;

    private static readonly SecurityPolicy _policy = SecurityPolicy.Default with
    {
        PasskeyRelyingPartyId = FakeAuthenticator.RP_ID,
        PasskeyRelyingPartyName = "Example",
    };

    public PasskeyProcessorTests()
    {
        _time.Setup(t => t.GetUtcNow()).Returns(() => _now);
        _passkeyRepo = _serviceFactory.GetRequiredService<IRepo<PasskeyEntity>>();
        _challengeRepo = _serviceFactory.GetRequiredService<IRepo<PasskeyChallengeEntity>>();
        _userRepo = _serviceFactory.GetRequiredService<IRepo<UserEntity>>();
    }

    public void Dispose() => _authenticator.Dispose();

    private PasskeyProcessor Processor(
        SecurityPolicy? policy = null,
        IRepo<PasskeyEntity>? passkeyRepo = null,
        IRepo<PasskeyChallengeEntity>? challengeRepo = null
    ) =>
        new(
            passkeyRepo ?? _passkeyRepo,
            challengeRepo ?? _challengeRepo,
            _userRepo,
            _serviceFactory.GetRequiredService<IReadonlyRepo<TotpAuthEntity>>(),
            new WebAuthnProvider(),
            new FixedSecurityPolicyProvider(policy ?? _policy),
            _serviceFactory.GetRequiredService<IValidationProvider>(),
            _time.Object,
            _serviceFactory.GetRequiredService<ILogger<PasskeyProcessor>>()
        );

    private async Task<UserEntity> CreateUserAsync() =>
        _user = await _userRepo.CreateAsync(
            new UserEntity
            {
                Id = Guid.CreateVersion7(),
                Username = $"user-{Guid.NewGuid():N}",
                Email = $"{Guid.NewGuid():N}@example.com",
                Accounts = [],
                Groups = [],
                Roles = [],
            }
        );

    private async Task<Guid> RegisterAsync(
        PasskeyProcessor processor,
        FakeAuthenticator? authenticator = null
    )
    {
        var start = await processor.StartPasskeyRegistrationAsync(_user.Id);
        var result = await processor.RegisterPasskeyAsync(
            _user.Id,
            new RegisterPasskeyRequest(
                Name: "Laptop",
                Attestation: (authenticator ?? _authenticator).Attest(
                    FakeAuthenticator.ChallengeOf(start.OptionsJson!)
                )
            )
        );
        Assert.Equal(RegisterPasskeyResultCode.Success, result.ResultCode);
        return result.PasskeyId;
    }

    [Fact]
    public async Task StartRegistration_Refuses_WhenPasskeysAreNotConfigured()
    {
        await CreateUserAsync();

        var result = await Processor(SecurityPolicy.Default)
            .StartPasskeyRegistrationAsync(_user.Id);

        Assert.Equal(
            StartPasskeyRegistrationResultCode.PasskeysNotConfiguredError,
            result.ResultCode
        );
    }

    [Fact]
    public async Task StartRegistration_GivesTheUserAStableHandle()
    {
        await CreateUserAsync();
        var processor = Processor();

        await processor.StartPasskeyRegistrationAsync(_user.Id);
        var handle = (await _userRepo.GetAsync(u => u.Id == _user.Id))!.WebAuthnUserHandle;
        await processor.StartPasskeyRegistrationAsync(_user.Id);

        Assert.NotNull(handle);
        Assert.NotEqual(_user.Id.ToString(), handle);
        Assert.Equal(handle, (await _userRepo.GetAsync(u => u.Id == _user.Id))!.WebAuthnUserHandle);
    }

    [Fact]
    public async Task Register_StoresThePasskey_AndListsIt()
    {
        await CreateUserAsync();
        var processor = Processor();

        var id = await RegisterAsync(processor);

        var stored = await _passkeyRepo.GetAsync(p => p.Id == id);
        Assert.Equal(_authenticator.CredentialId, stored!.CredentialId);
        Assert.Equal("internal", stored.Transports);
        var listed = Assert.Single((await processor.ListPasskeysAsync(_user.Id)).Item!);
        Assert.Equal(new Passkey(id, "Laptop", stored.CreatedUtc, null, true), listed);
    }

    [Fact]
    public async Task Register_UsesAChallengeOnce()
    {
        await CreateUserAsync();
        var processor = Processor();
        var start = await processor.StartPasskeyRegistrationAsync(_user.Id);
        var attestation = _authenticator.Attest(FakeAuthenticator.ChallengeOf(start.OptionsJson!));
        await processor.RegisterPasskeyAsync(
            _user.Id,
            new RegisterPasskeyRequest(Name: "One", Attestation: attestation)
        );

        var again = await processor.RegisterPasskeyAsync(
            _user.Id,
            new RegisterPasskeyRequest(Name: "Two", Attestation: attestation)
        );

        Assert.Equal(RegisterPasskeyResultCode.ChallengeNotFoundError, again.ResultCode);
    }

    [Fact]
    public async Task Register_Refuses_AnExpiredChallenge()
    {
        await CreateUserAsync();
        var processor = Processor();
        var start = await processor.StartPasskeyRegistrationAsync(_user.Id);
        _now = _now.AddSeconds(_policy.MfaChallengeTimeoutSeconds + 1);

        var result = await processor.RegisterPasskeyAsync(
            _user.Id,
            new RegisterPasskeyRequest(
                Name: "Laptop",
                Attestation: _authenticator.Attest(
                    FakeAuthenticator.ChallengeOf(start.OptionsJson!)
                )
            )
        );

        Assert.Equal(RegisterPasskeyResultCode.ChallengeNotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task Register_Refuses_AnotherUsersChallenge()
    {
        await CreateUserAsync();
        var processor = Processor();
        var start = await processor.StartPasskeyRegistrationAsync(_user.Id);
        var victim = _user;
        await CreateUserAsync();

        var result = await processor.RegisterPasskeyAsync(
            _user.Id,
            new RegisterPasskeyRequest(
                Name: "Laptop",
                Attestation: _authenticator.Attest(
                    FakeAuthenticator.ChallengeOf(start.OptionsJson!)
                )
            )
        );

        Assert.Equal(RegisterPasskeyResultCode.ChallengeNotFoundError, result.ResultCode);
        Assert.False(await _passkeyRepo.AnyAsync(p => p.UserId == victim.Id));
    }

    [Fact]
    public async Task Register_Refuses_AnAttestationThatDoesNotCheckOut()
    {
        await CreateUserAsync();
        var processor = Processor();
        var start = await processor.StartPasskeyRegistrationAsync(_user.Id);

        var result = await processor.RegisterPasskeyAsync(
            _user.Id,
            new RegisterPasskeyRequest(
                Name: "Laptop",
                Attestation: _authenticator.Attest(
                    FakeAuthenticator.ChallengeOf(start.OptionsJson!),
                    rpId: "evil.test"
                )
            )
        );

        Assert.Equal(RegisterPasskeyResultCode.InvalidAttestationError, result.ResultCode);
    }

    [Fact]
    public async Task Register_Refuses_ACredentialAlreadyRegistered()
    {
        await CreateUserAsync();
        var processor = Processor();
        await RegisterAsync(processor);
        var start = await processor.StartPasskeyRegistrationAsync(_user.Id);

        var result = await processor.RegisterPasskeyAsync(
            _user.Id,
            new RegisterPasskeyRequest(
                Name: "Again",
                Attestation: _authenticator.Attest(
                    FakeAuthenticator.ChallengeOf(start.OptionsJson!)
                )
            )
        );

        Assert.Equal(RegisterPasskeyResultCode.CredentialExistsError, result.ResultCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Register_NamesAPasskeyGivenNoName_WithTheNextFreeNumber(string? name)
    {
        await CreateUserAsync();
        var processor = Processor();
        using var second = FakeAuthenticator.Es256();
        await RegisterAsync(processor);

        var start = await processor.StartPasskeyRegistrationAsync(_user.Id);
        var result = await processor.RegisterPasskeyAsync(
            _user.Id,
            new RegisterPasskeyRequest(
                second.Attest(FakeAuthenticator.ChallengeOf(start.OptionsJson!)),
                name
            )
        );

        Assert.Equal(RegisterPasskeyResultCode.Success, result.ResultCode);
        var names = (await processor.ListPasskeysAsync(_user.Id)).Item!.Select(p => p.Name);
        Assert.Equal(["Laptop", "Passkey 1"], names.Order());
    }

    [Fact]
    public async Task Register_Refuses_ANameTooLong()
    {
        await CreateUserAsync();
        var processor = Processor();
        var start = await processor.StartPasskeyRegistrationAsync(_user.Id);

        var result = await processor.RegisterPasskeyAsync(
            _user.Id,
            new RegisterPasskeyRequest(
                _authenticator.Attest(FakeAuthenticator.ChallengeOf(start.OptionsJson!)),
                new string('x', Passkey.NAME_MAX_LENGTH + 1)
            )
        );

        Assert.Equal(RegisterPasskeyResultCode.ValidationError, result.ResultCode);
    }

    [Fact]
    public async Task Verify_AcceptsTheUsersPasskey_AndRecordsTheUse()
    {
        await CreateUserAsync();
        var processor = Processor();
        var id = await RegisterAsync(processor);
        _authenticator.SignCount = 1;
        var start = await processor.StartPasskeyVerificationAsync(
            _user.Id,
            PasskeyChallengePurpose.Reauthenticate,
            null
        );

        var verified = await processor.VerifyPasskeyAsync(
            _user.Id,
            _authenticator.Assert(FakeAuthenticator.ChallengeOf(start.OptionsJson!)),
            PasskeyChallengePurpose.Reauthenticate,
            null
        );

        Assert.True(verified);
        var stored = await _passkeyRepo.GetAsync(p => p.Id == id);
        Assert.Equal(1, stored!.SignCount);
        Assert.Equal(_now.UtcDateTime, stored.LastUsedUtc);
    }

    [Fact]
    public async Task Verify_Refuses_AChallengeMadeForAnotherPurpose()
    {
        await CreateUserAsync();
        var processor = Processor();
        await RegisterAsync(processor);
        var start = await processor.StartPasskeyVerificationAsync(
            _user.Id,
            PasskeyChallengePurpose.Reauthenticate,
            null
        );

        Assert.False(
            await processor.VerifyPasskeyAsync(
                _user.Id,
                _authenticator.Assert(FakeAuthenticator.ChallengeOf(start.OptionsJson!)),
                PasskeyChallengePurpose.SignIn,
                null
            )
        );
    }

    [Fact]
    public async Task Verify_Refuses_ASignInChallengeForAnotherMfaChallenge()
    {
        await CreateUserAsync();
        var processor = Processor();
        await RegisterAsync(processor);
        var start = await processor.StartPasskeyVerificationAsync(
            _user.Id,
            PasskeyChallengePurpose.SignIn,
            Guid.CreateVersion7()
        );

        Assert.False(
            await processor.VerifyPasskeyAsync(
                _user.Id,
                _authenticator.Assert(FakeAuthenticator.ChallengeOf(start.OptionsJson!)),
                PasskeyChallengePurpose.SignIn,
                Guid.CreateVersion7()
            )
        );
    }

    [Fact]
    public async Task Verify_UsesAChallengeOnce()
    {
        await CreateUserAsync();
        var processor = Processor();
        await RegisterAsync(processor);
        var start = await processor.StartPasskeyVerificationAsync(
            _user.Id,
            PasskeyChallengePurpose.Reauthenticate,
            null
        );
        var assertion = _authenticator.Assert(FakeAuthenticator.ChallengeOf(start.OptionsJson!));
        await processor.VerifyPasskeyAsync(
            _user.Id,
            assertion,
            PasskeyChallengePurpose.Reauthenticate,
            null
        );

        Assert.False(
            await processor.VerifyPasskeyAsync(
                _user.Id,
                assertion,
                PasskeyChallengePurpose.Reauthenticate,
                null
            )
        );
    }

    [Fact]
    public async Task Verify_Refuses_AChallengeAnotherRequestUsedAfterThisOneReadIt()
    {
        await CreateUserAsync();
        var processor = Processor();
        await RegisterAsync(processor);
        var start = await processor.StartPasskeyVerificationAsync(
            _user.Id,
            PasskeyChallengePurpose.Reauthenticate,
            null
        );
        var assertion = _authenticator.Assert(FakeAuthenticator.ChallengeOf(start.OptionsJson!));
        var stored = (
            await _challengeRepo.GetAsync(c =>
                c.UserId == _user.Id && c.Purpose == PasskeyChallengePurpose.Reauthenticate
            )
        )!;
        var readBeforeTheOtherRequest = new PasskeyChallengeEntity
        {
            Id = stored.Id,
            UserId = stored.UserId,
            Purpose = stored.Purpose,
            Challenge = stored.Challenge,
            MfaChallengeId = stored.MfaChallengeId,
            ExpiresUtc = stored.ExpiresUtc,
        };
        await _challengeRepo.ExecuteUpdateAsync(
            c => c.Id == stored.Id,
            u => u.SetProperty(c => c.UsedUtc, _now.UtcDateTime)
        );

        Assert.False(
            await Processor(challengeRepo: StaleReads(_challengeRepo, readBeforeTheOtherRequest))
                .VerifyPasskeyAsync(
                    _user.Id,
                    assertion,
                    PasskeyChallengePurpose.Reauthenticate,
                    null
                )
        );
    }

    [Fact]
    public async Task Verify_Refuses_ASignCountAnotherRequestAdvancedAfterThisOneReadIt()
    {
        await CreateUserAsync();
        var processor = Processor();
        var passkeyId = await RegisterAsync(processor);
        var start = await processor.StartPasskeyVerificationAsync(
            _user.Id,
            PasskeyChallengePurpose.Reauthenticate,
            null
        );
        _authenticator.SignCount = 5;
        var assertion = _authenticator.Assert(FakeAuthenticator.ChallengeOf(start.OptionsJson!));
        var stored = (await _passkeyRepo.GetAsync(p => p.Id == passkeyId))!;
        var readBeforeTheOtherRequest = new PasskeyEntity
        {
            Id = stored.Id,
            UserId = stored.UserId,
            CredentialId = stored.CredentialId,
            PublicKey = stored.PublicKey,
            Algorithm = stored.Algorithm,
            SignCount = stored.SignCount,
            Name = stored.Name,
            Transports = stored.Transports,
        };
        await _passkeyRepo.ExecuteUpdateAsync(
            p => p.Id == passkeyId,
            u => u.SetProperty(p => p.SignCount, 5L)
        );

        Assert.False(
            await Processor(passkeyRepo: StaleReads(_passkeyRepo, readBeforeTheOtherRequest))
                .VerifyPasskeyAsync(
                    _user.Id,
                    assertion,
                    PasskeyChallengePurpose.Reauthenticate,
                    null
                )
        );
    }

    private static IRepo<T> StaleReads<T>(IRepo<T> repo, T stale)
        where T : class
    {
        var mock = new Mock<IRepo<T>>();
        mock.Setup(r =>
                r.GetAsync(
                    It.IsAny<Expression<Func<T, bool>>>(),
                    It.IsAny<Func<IQueryable<T>, IOrderedQueryable<T>>?>(),
                    It.IsAny<Func<IQueryable<T>, IQueryable<T>>?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(stale);
        mock.Setup(r =>
                r.ExecuteUpdateAsync(
                    It.IsAny<Expression<Func<T, bool>>>(),
                    It.IsAny<Action<IUpdateSetters<T>>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (
                    Expression<Func<T, bool>> query,
                    Action<IUpdateSetters<T>> set,
                    CancellationToken token
                ) => repo.ExecuteUpdateAsync(query, set, token)
            );
        return mock.Object;
    }

    [Fact]
    public async Task Verify_Refuses_AnotherUsersPasskey()
    {
        await CreateUserAsync();
        var processor = Processor();
        await RegisterAsync(processor);
        var owner = _user;
        await CreateUserAsync();
        using var mine = FakeAuthenticator.Es256();
        await RegisterAsync(processor, mine);
        var start = await processor.StartPasskeyVerificationAsync(
            _user.Id,
            PasskeyChallengePurpose.Reauthenticate,
            null
        );

        Assert.False(
            await processor.VerifyPasskeyAsync(
                _user.Id,
                _authenticator.Assert(FakeAuthenticator.ChallengeOf(start.OptionsJson!)),
                PasskeyChallengePurpose.Reauthenticate,
                null
            )
        );
        Assert.NotEqual(owner.Id, _user.Id);
    }

    [Fact]
    public async Task Verify_Refuses_AUserHandleThatIsNotTheUsers()
    {
        await CreateUserAsync();
        var processor = Processor();
        await RegisterAsync(processor);
        var start = await processor.StartPasskeyVerificationAsync(
            _user.Id,
            PasskeyChallengePurpose.Reauthenticate,
            null
        );

        Assert.False(
            await processor.VerifyPasskeyAsync(
                _user.Id,
                _authenticator.Assert(
                    FakeAuthenticator.ChallengeOf(start.OptionsJson!),
                    userHandle: "other"
                ),
                PasskeyChallengePurpose.Reauthenticate,
                null
            )
        );
    }

    [Fact]
    public async Task StartVerification_Refuses_WhenTheUserHasNoPasskey()
    {
        await CreateUserAsync();

        var result = await Processor()
            .StartPasskeyVerificationAsync(_user.Id, PasskeyChallengePurpose.Reauthenticate, null);

        Assert.Equal(StartPasskeyVerificationResultCode.NoPasskeysError, result.ResultCode);
    }

    [Fact]
    public async Task Modify_RenamesOnlyTheUsersOwnPasskey()
    {
        await CreateUserAsync();
        var processor = Processor();
        var id = await RegisterAsync(processor);

        var stranger = await processor.ModifyPasskeyAsync(
            Guid.CreateVersion7(),
            new UpdatePasskeyRequest(id, "Stolen")
        );
        var own = await processor.ModifyPasskeyAsync(
            _user.Id,
            new UpdatePasskeyRequest(id, " Phone ")
        );

        Assert.Equal(ModifyResultCode.NotFoundError, stranger.ResultCode);
        Assert.Equal(ModifyResultCode.Success, own.ResultCode);
        Assert.Equal("Phone", (await _passkeyRepo.GetAsync(p => p.Id == id))!.Name);
    }

    [Fact]
    public async Task Deregister_RemovesOnlyTheUsersOwnPasskey()
    {
        await CreateUserAsync();
        var processor = Processor();
        var id = await RegisterAsync(processor);

        var stranger = await processor.DeregisterPasskeyAsync(Guid.CreateVersion7(), id);
        var own = await processor.DeregisterPasskeyAsync(_user.Id, id);

        Assert.Equal(DeregisterPasskeyResultCode.NotFoundError, stranger.ResultCode);
        Assert.Equal(DeregisterPasskeyResultCode.Success, own.ResultCode);
        Assert.Equal(0, await processor.CountPasskeysAsync(_user.Id));
    }

    [Fact]
    public async Task CountPasskeyOnlyUsers_LeavesOutUsersWithTotp()
    {
        await CreateUserAsync();
        var processor = Processor();
        await RegisterAsync(processor);
        await CreateUserAsync();
        using var second = FakeAuthenticator.Es256();
        await RegisterAsync(processor, second);
        await _serviceFactory
            .GetRequiredService<IRepo<TotpAuthEntity>>()
            .CreateAsync(
                new TotpAuthEntity
                {
                    Id = Guid.CreateVersion7(),
                    UserId = _user.Id,
                    EncryptedSecret = "secret",
                    IsEnabled = true,
                }
            );

        Assert.Equal(1, await processor.CountPasskeyOnlyUsersAsync());
    }
}
