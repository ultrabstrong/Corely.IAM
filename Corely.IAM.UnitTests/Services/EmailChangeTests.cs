using System.Text.Json;
using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.BasicAuths.Entities;
using Corely.IAM.EmailVerifications.Models;
using Corely.IAM.EmailVerifications.Providers;
using Corely.IAM.FederatedIdentities.Entities;
using Corely.IAM.IdentityProviders.Enums;
using Corely.IAM.IdentityProviders.Models;
using Corely.IAM.IdentityProviders.Providers;
using Corely.IAM.IdentityProviders.Types;
using Corely.IAM.Models;
using Corely.IAM.PasswordRecoveries.Models;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Models;
using Corely.IAM.Services;
using Corely.IAM.TotpAuths.Entities;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.TotpAuths.Providers;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Providers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Corely.IAM.UnitTests.Services;

public class EmailChangeTests
{
    private const string EMAIL = "owner@example.com";
    private const string NEW_EMAIL = "new.address@example.com";
    private const string USERNAME = "owner";
    private const string PASSWORD = "Test1234!";
    private const string GOOGLE_ISSUER = "https://accounts.google.com";

    private readonly Clock _clock = new();
    private readonly List<EmailVerificationDelivery> _sent = [];
    private readonly Mock<IEmailVerificationSender> _sender = new();
    private EmailVerificationSendResultCode _delivery = EmailVerificationSendResultCode.Sent;
    private ServiceFactory _factory;
    private Guid _userId;
    private string[] _recoveryCodes = [];

    public EmailChangeTests()
    {
        _sender
            .Setup(s => s.SendAsync(It.IsAny<EmailVerificationDelivery>()))
            .Callback<EmailVerificationDelivery>(_sent.Add)
            .ReturnsAsync(() => new EmailVerificationSendResult(_delivery));
        _factory = Factory(withSender: true);
    }

    private ServiceFactory Factory(bool withSender) =>
        new(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_clock);
            services.AddSingleton(GoogleSettings());
            services.AddSingleton(GoogleClient());
            if (withSender)
                services.AddSingleton(_sender.Object);
        });

    private static IIdentityProviderSettingsProvider GoogleSettings()
    {
        var settings = new Mock<IIdentityProviderSettingsProvider>();
        settings
            .Setup(s => s.GetUsableAsync(IdentityProviderType.Google))
            .ReturnsAsync(
                new ResolvedIdentityProvider(
                    new(
                        IdentityProviderType.Google,
                        true,
                        true,
                        "client-id",
                        IdentityProviderCredentialKind.ClientSecret,
                        true,
                        null,
                        null
                    ),
                    "secret",
                    null
                )
            );
        return settings.Object;
    }

    private static IFederationClient GoogleClient()
    {
        var client = new Mock<IFederationClient>();
        client
            .Setup(c =>
                c.RedeemAsync(
                    It.IsAny<IdentityProviderDefinition>(),
                    It.IsAny<ResolvedIdentityProvider>(),
                    It.IsAny<FederatedSignInCorrelation>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<DateTime>()
                )
            )
            .ReturnsAsync(
                new ExternalIdentity(
                    IdentityProviderType.Google,
                    GOOGLE_ISSUER,
                    "new-address-owner",
                    NEW_EMAIL,
                    true,
                    null
                )
            );
        return client.Object;
    }

    private T Get<T>()
        where T : notnull => _factory.GetRequiredService<T>();

    private async Task<UserEntity> UserAsync() =>
        (await Get<IRepo<UserEntity>>().GetAsync(u => u.Id == _userId))!;

    private Task<bool> HasTwoFactorAsync() =>
        Get<IRepo<TotpAuthEntity>>().AnyAsync(t => t.UserId == _userId && t.IsEnabled);

    private async Task SignInAsync(bool confirmed = true, bool twoFactor = true)
    {
        var registered = await Get<IRegistrationService>()
            .RegisterUserAsync(new RegisterUserRequest(USERNAME, EMAIL, PASSWORD));
        Assert.Equal(RegisterUserResultCode.Success, registered.ResultCode);
        _userId = registered.CreatedUserId;
        if (confirmed)
        {
            var user = await UserAsync();
            user.EmailVerifiedUtc = _clock.Now;
            await Get<IRepo<UserEntity>>().UpdateAsync(user);
        }

        Get<IUserContextSetter>()
            .SetUserContext(
                new UserContext(
                    new User
                    {
                        Id = _userId,
                        Username = USERNAME,
                        Email = EMAIL,
                    },
                    null,
                    "device",
                    []
                )
            );
        if (!twoFactor)
            return;

        var totp = await Get<IMfaService>().EnableTotpAsync(new EnableTotpRequest());
        _recoveryCodes = totp.RecoveryCodes!;
        var turnedOn = await Get<IMfaService>()
            .ConfirmTotpAsync(
                new ConfirmTotpRequest(Get<ITotpProvider>().GenerateCode(totp.Secret!))
            );
        Assert.Equal(ConfirmTotpResultCode.Success, turnedOn.ResultCode);
    }

    private Task<ModifyResult> ChangeAsync(
        AccountKeyProof? proof,
        string email = NEW_EMAIL,
        string username = USERNAME
    ) =>
        Get<IModificationService>()
            .ModifyUserAsync(new UpdateUserRequest(_userId, username, email) { Proof = proof });

    private AccountKeyProof ValidProof(int recoveryCode = 0) =>
        new(PASSWORD, _recoveryCodes.ElementAtOrDefault(recoveryCode));

    private async Task RequestChangeAsync()
    {
        await SignInAsync();
        var result = await ChangeAsync(ValidProof());
        Assert.Equal(ModifyResultCode.EmailConfirmationPending, result.ResultCode);
    }

    private Task<VerifyEmailResult> OpenLinkAsync(int link = 0) =>
        Get<IEmailVerificationService>().VerifyEmailAsync(new(_sent[link].Token));

    private async Task<bool> RecoverPasswordAsync(string email)
    {
        var requested = await Get<IPasswordRecoveryService>()
            .RequestPasswordRecoveryAsync(new RequestPasswordRecoveryRequest(email));
        if (requested.RecoveryToken is not { } token)
            return false;

        var reset = await Get<IPasswordRecoveryService>()
            .ResetPasswordWithRecoveryAsync(
                new ResetPasswordWithRecoveryRequest(token, "Another1234!")
            );
        return reset.ResultCode == ResetPasswordWithRecoveryResultCode.Success;
    }

    private Task<CompleteFederatedSignInResult> SignUpWithGoogleAsync() =>
        Get<IFederatedSignInService>()
            .CompleteFederatedSignInAsync(
                new CompleteFederatedSignInRequest(
                    new(
                        IdentityProviderType.Google,
                        FederatedSignInPurpose.SignIn,
                        "state",
                        "verifier",
                        "nonce",
                        GOOGLE_ISSUER,
                        _clock.Now
                    ),
                    "https://app.test/signin/callback/google",
                    "device",
                    "code",
                    "state",
                    null,
                    null
                )
            );

    private async Task AssertUnchangedAsync()
    {
        var user = await UserAsync();
        Assert.Equal(EMAIL, user.Email);
        Assert.Equal(USERNAME, user.Username);
        Assert.NotNull(user.EmailVerifiedUtc);
        Assert.True(await HasTwoFactorAsync());
    }

    [Fact]
    public async Task AStolenSession_CannotChangeTheEmail_AndRecoverTheTwoFactorAway()
    {
        await SignInAsync();

        var changed = await ChangeAsync(proof: null);
        var recovered = await RecoverPasswordAsync(NEW_EMAIL);

        Assert.Equal(ModifyResultCode.InvalidCurrentPasswordError, changed.ResultCode);
        Assert.False(recovered);
        await AssertUnchangedAsync();
    }

    [Theory]
    [InlineData(null, false, ModifyResultCode.InvalidCurrentPasswordError)]
    [InlineData("wrong", true, ModifyResultCode.InvalidCurrentPasswordError)]
    [InlineData(PASSWORD, false, ModifyResultCode.SecondFactorRequiredError)]
    [InlineData(PASSWORD, true, ModifyResultCode.InvalidSecondFactorError)]
    public async Task AnUnprovenChange_ChangesNothing_AndSendsNothing(
        string? password,
        bool wrongCode,
        ModifyResultCode expected
    )
    {
        await SignInAsync();

        var result = await ChangeAsync(
            new AccountKeyProof(password, wrongCode ? "AAAA-AAAA" : null),
            username: "renamed"
        );

        Assert.Equal(expected, result.ResultCode);
        Assert.Empty(_sent);
        await AssertUnchangedAsync();
    }

    [Fact]
    public async Task AWrongPassword_CountsTowardTheLockout()
    {
        await SignInAsync();

        await ChangeAsync(new AccountKeyProof("wrong", null));

        Assert.Equal(1, (await UserAsync()).FailedLoginsSinceLastSuccess);
    }

    [Fact]
    public async Task AUserWithNoPassword_MustSignInAgainWithALinkedIdentity()
    {
        await SignInAsync(twoFactor: false);
        var password = await Get<IRepo<BasicAuthEntity>>().GetAsync(b => b.UserId == _userId);
        await Get<IRepo<BasicAuthEntity>>().DeleteAsync(password!);
        await Get<IRepo<FederatedIdentityEntity>>()
            .CreateAsync(
                new FederatedIdentityEntity
                {
                    Id = Guid.CreateVersion7(),
                    UserId = _userId,
                    Issuer = GOOGLE_ISSUER,
                    Subject = "owner",
                }
            );

        var result = await ChangeAsync(proof: null);

        Assert.Equal(ModifyResultCode.FederatedSignInRequiredError, result.ResultCode);
        Assert.Equal(EMAIL, (await UserAsync()).Email);
    }

    [Fact]
    public async Task AUsernameChange_NeedsNoProof()
    {
        await SignInAsync();

        var result = await ChangeAsync(proof: null, email: EMAIL, username: "renamed");

        Assert.Equal(ModifyResultCode.Success, result.ResultCode);
        var user = await UserAsync();
        Assert.Equal("renamed", user.Username);
        Assert.NotNull(user.EmailVerifiedUtc);
    }

    [Fact]
    public async Task AProvenChange_KeepsTheOldEmail_AndSavesTheUsername_UntilTheLinkIsOpened()
    {
        await SignInAsync();

        var result = await ChangeAsync(ValidProof(), username: "renamed");

        Assert.Equal(ModifyResultCode.EmailConfirmationPending, result.ResultCode);
        Assert.Equal(NEW_EMAIL, Assert.Single(_sent).Email);
        var user = await UserAsync();
        Assert.Equal("renamed", user.Username);
        Assert.Equal(EMAIL, user.Email);
        Assert.NotNull(user.EmailVerifiedUtc);
        Assert.False(await RecoverPasswordAsync(NEW_EMAIL));
        Assert.True(await RecoverPasswordAsync(EMAIL));
        Assert.True(await HasTwoFactorAsync());
    }

    [Fact]
    public async Task OpeningTheLink_SwapsTheEmail_AndTwoFactorSurvivesARecovery()
    {
        await RequestChangeAsync();

        var first = await OpenLinkAsync();
        var second = await OpenLinkAsync();

        Assert.Equal(VerifyEmailResultCode.Success, first.ResultCode);
        Assert.Equal(NEW_EMAIL, first.Email);
        Assert.Equal(VerifyEmailResultCode.Success, second.ResultCode);
        var user = await UserAsync();
        Assert.Equal(NEW_EMAIL, user.Email);
        Assert.NotNull(user.EmailVerifiedUtc);
        Assert.False(await RecoverPasswordAsync(EMAIL));
        Assert.True(await RecoverPasswordAsync(NEW_EMAIL));
        Assert.True(await HasTwoFactorAsync());
    }

    [Fact]
    public async Task AUsedLink_CannotBringAnOldEmailBack()
    {
        await RequestChangeAsync();
        await OpenLinkAsync();
        _clock.Advance(SecurityPolicy.EMAIL_VERIFICATION_RESEND_SECONDS_DEFAULT);
        await ChangeAsync(ValidProof(1), email: "third@example.com");
        await OpenLinkAsync(link: 1);

        var result = await OpenLinkAsync();

        Assert.Equal(VerifyEmailResultCode.EmailChangedError, result.ResultCode);
        Assert.Equal("third@example.com", (await UserAsync()).Email);
    }

    [Fact]
    public async Task AGoogleSignUpWithTheNewEmail_NeverTouchesTheUser_AndTakesTheAddress()
    {
        await RequestChangeAsync();

        var signUp = await SignUpWithGoogleAsync();
        var opened = await OpenLinkAsync();

        Assert.Equal(CompleteFederatedSignInResultCode.Success, signUp.ResultCode);
        Assert.True(signUp.CreatedUser);
        Assert.Equal(VerifyEmailResultCode.EmailExistsError, opened.ResultCode);
        await AssertUnchangedAsync();
    }

    [Fact]
    public async Task AGoogleSignUpWithTheNewEmail_IsRefused_OnceTheLinkIsOpened()
    {
        await RequestChangeAsync();
        await OpenLinkAsync();

        var signUp = await SignUpWithGoogleAsync();

        Assert.Equal(CompleteFederatedSignInResultCode.EmailInUseError, signUp.ResultCode);
        Assert.True(await HasTwoFactorAsync());
    }

    [Fact]
    public async Task AnExpiredLink_ChangesNothing()
    {
        await RequestChangeAsync();
        _clock.Advance(SecurityPolicy.EMAIL_VERIFICATION_TTL_SECONDS_DEFAULT);

        var result = await OpenLinkAsync();

        Assert.Equal(VerifyEmailResultCode.EmailVerificationExpiredError, result.ResultCode);
        await AssertUnchangedAsync();
    }

    [Fact]
    public async Task AReplacedLink_ChangesNothing_AndTheNewestWorks()
    {
        await RequestChangeAsync();
        var early = await ChangeAsync(ValidProof(1), email: "third@example.com");
        _clock.Advance(SecurityPolicy.EMAIL_VERIFICATION_RESEND_SECONDS_DEFAULT);
        var later = await ChangeAsync(ValidProof(2), email: "third@example.com");

        var replaced = await OpenLinkAsync();
        await AssertUnchangedAsync();
        var newest = await OpenLinkAsync(link: 1);

        Assert.Equal(ModifyResultCode.ResendCooldownError, early.ResultCode);
        Assert.Equal(ModifyResultCode.EmailConfirmationPending, later.ResultCode);
        Assert.Equal(VerifyEmailResultCode.EmailVerificationInvalidatedError, replaced.ResultCode);
        Assert.Equal(VerifyEmailResultCode.Success, newest.ResultCode);
        Assert.Equal("third@example.com", (await UserAsync()).Email);
    }

    [Fact]
    public async Task ARefusedLink_OnlyCancelsTheChange()
    {
        await RequestChangeAsync();

        var refused = await Get<IEmailVerificationService>()
            .RejectEmailVerificationAsync(new(_sent[0].Token));
        var opened = await OpenLinkAsync();

        Assert.Equal(RejectEmailVerificationResultCode.Success, refused.ResultCode);
        Assert.True(refused.EmailChangeCancelled);
        Assert.False(refused.Removed);
        Assert.Equal(VerifyEmailResultCode.EmailVerificationInvalidatedError, opened.ResultCode);
        await AssertUnchangedAsync();
    }

    [Fact]
    public async Task APasswordRecovery_CancelsAPendingChange()
    {
        await RequestChangeAsync();

        Assert.True(await RecoverPasswordAsync(EMAIL));
        var result = await OpenLinkAsync();

        Assert.Equal(VerifyEmailResultCode.EmailVerificationInvalidatedError, result.ResultCode);
        await AssertUnchangedAsync();
    }

    [Fact]
    public async Task ALinkThatCannotBeSent_ChangesNothing_AndNeverWorks()
    {
        await SignInAsync();
        _delivery = EmailVerificationSendResultCode.NotSent;

        var result = await ChangeAsync(ValidProof(), username: "renamed");
        var opened = await OpenLinkAsync();

        Assert.Equal(ModifyResultCode.EmailNotSentError, result.ResultCode);
        Assert.Equal(VerifyEmailResultCode.EmailVerificationInvalidatedError, opened.ResultCode);
        await AssertUnchangedAsync();
    }

    [Fact]
    public async Task AnUnconfirmedEmail_ChangesAtOnce_WithProof()
    {
        await SignInAsync(confirmed: false, twoFactor: false);

        var unproven = await ChangeAsync(proof: null);
        var proven = await ChangeAsync(ValidProof());

        Assert.Equal(ModifyResultCode.InvalidCurrentPasswordError, unproven.ResultCode);
        Assert.Equal(ModifyResultCode.Success, proven.ResultCode);
        Assert.Equal(NEW_EMAIL, (await UserAsync()).Email);
    }

    [Fact]
    public async Task WithNoSender_TheEmailChangesAtOnce_WithProof_AndTwoFactorSurvivesARecovery()
    {
        _factory = Factory(withSender: false);
        await SignInAsync();

        var unproven = await ChangeAsync(proof: null);
        await AssertUnchangedAsync();
        var proven = await ChangeAsync(ValidProof());

        Assert.Equal(ModifyResultCode.InvalidCurrentPasswordError, unproven.ResultCode);
        Assert.Equal(ModifyResultCode.Success, proven.ResultCode);
        var user = await UserAsync();
        Assert.Equal(NEW_EMAIL, user.Email);
        Assert.Null(user.EmailVerifiedUtc);
        Assert.True(await RecoverPasswordAsync(NEW_EMAIL));
        Assert.True(await HasTwoFactorAsync());
    }

    [Fact]
    public void TheProof_IsNeverSerialized()
    {
        var request = new UpdateUserRequest(Guid.CreateVersion7(), USERNAME, NEW_EMAIL)
        {
            Proof = new AccountKeyProof(PASSWORD, "123456"),
        };

        var json = JsonSerializer.Serialize(request);

        Assert.DoesNotContain(nameof(UpdateUserRequest.Proof), json);
        Assert.DoesNotContain(PASSWORD, request.ToString());
        Assert.Equal(
            request with
            {
                Proof = null,
            },
            JsonSerializer.Deserialize<UpdateUserRequest>(json)
        );
    }

    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        public DateTime Now => _now.UtcDateTime;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(int seconds) => _now = _now.AddSeconds(seconds);
    }
}
