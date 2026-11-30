using Corely.IAM.IntegrationTests.Infrastructure;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Entities;
using Corely.IAM.RecoveryCodes.Entities;
using Corely.IAM.Services;
using Corely.IAM.UnitTests;
using Corely.IAM.Users.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Corely.IAM.IntegrationTests.Persistence;

public class PasskeyTests : IAsyncLifetime
{
    private readonly IamScenario _scenario = new(
        new Dictionary<string, string?>
        {
            ["SecurityOptions:PasskeyRelyingPartyId"] = FakeAuthenticator.RP_ID,
            ["SecurityOptions:PasskeyRelyingPartyName"] = "Example",
        }
    );
    private readonly FakeAuthenticator _authenticator = FakeAuthenticator.Es256();

    public ValueTask InitializeAsync() => _scenario.InitializeAsync();

    public ValueTask DisposeAsync()
    {
        _authenticator.Dispose();
        return _scenario.DisposeAsync();
    }

    private Task<RegisterPasskeyResult> RegisterPasskeyAsync(
        string username,
        FakeAuthenticator? authenticator = null
    ) =>
        _scenario.ActAsAsync(
            username,
            null,
            async services =>
            {
                var registration = services.GetRequiredService<IRegistrationService>();
                var start = await registration.StartPasskeyRegistrationAsync(
                    new StartPasskeyRegistrationRequest()
                );
                Assert.Equal(StartPasskeyRegistrationResultCode.Success, start.ResultCode);
                return await registration.RegisterPasskeyAsync(
                    new RegisterPasskeyRequest(
                        Name: "Laptop",
                        Attestation: (authenticator ?? _authenticator).Attest(
                            FakeAuthenticator.ChallengeOf(start.OptionsJson!)
                        )
                    )
                );
            }
        );

    [Fact]
    public async Task APasskey_IsTheSecondFactorAtSignIn_FromRegistrationToSession()
    {
        var registered = await RegisterPasskeyAsync(_scenario.OutsiderUsername);
        Assert.Equal(RegisterPasskeyResultCode.Success, registered.ResultCode);
        Assert.NotNull(registered.RecoveryCodes);

        var result = await _scenario.Host.WithScopeAsync(async services =>
        {
            var authentication = services.GetRequiredService<IAuthenticationService>();
            var signIn = await authentication.SignInAsync(
                new SignInRequest(_scenario.OutsiderUsername, IamScenario.Password, "device")
            );
            Assert.Equal(SignInResultCode.MfaRequiredChallenge, signIn.ResultCode);
            Assert.True(signIn.SecondFactors!.Passkey);

            var start = await authentication.StartPasskeyMfaAsync(
                new StartPasskeyMfaRequest(signIn.MfaChallengeToken!)
            );
            Assert.Equal(StartPasskeyVerificationResultCode.Success, start.ResultCode);
            _authenticator.SignCount = 1;
            return await authentication.VerifyMfaAsync(
                new VerifyMfaRequest(
                    signIn.MfaChallengeToken!,
                    null,
                    _authenticator.Assert(FakeAuthenticator.ChallengeOf(start.OptionsJson!))
                )
            );
        });

        Assert.Equal(SignInResultCode.Success, result.ResultCode);
        Assert.NotNull(result.AuthToken);
        var stored = await _scenario.Host.QueryAsync(db =>
            db.Set<PasskeyEntity>().SingleAsync(p => p.UserId == _scenario.OutsiderUserId)
        );
        Assert.Equal(1, stored.SignCount);
        Assert.NotNull(stored.LastUsedUtc);
    }

    [Fact]
    public async Task ARecoveryCode_StandsInForAPasskey()
    {
        var registered = await RegisterPasskeyAsync(_scenario.OutsiderUsername);

        var result = await _scenario.Host.WithScopeAsync(async services =>
        {
            var authentication = services.GetRequiredService<IAuthenticationService>();
            var signIn = await authentication.SignInAsync(
                new SignInRequest(_scenario.OutsiderUsername, IamScenario.Password, "device")
            );
            return await authentication.VerifyMfaAsync(
                new VerifyMfaRequest(signIn.MfaChallengeToken!, registered.RecoveryCodes![0])
            );
        });

        Assert.Equal(SignInResultCode.Success, result.ResultCode);
    }

    [Fact]
    public async Task TheSameCredential_CannotBeRegisteredTwice()
    {
        await RegisterPasskeyAsync(_scenario.OutsiderUsername);

        var again = await RegisterPasskeyAsync(_scenario.OwnerUsername);

        Assert.Equal(RegisterPasskeyResultCode.CredentialExistsError, again.ResultCode);
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            _scenario.Host.QueryAsync(async db =>
            {
                db.Set<PasskeyEntity>()
                    .Add(
                        new PasskeyEntity
                        {
                            Id = Guid.CreateVersion7(),
                            UserId = _scenario.OwnerUserId,
                            CredentialId = _authenticator.CredentialId,
                            PublicKey = "key",
                            Name = "Copy",
                        }
                    );
                return await db.SaveChangesAsync();
            })
        );
    }

    [Fact]
    public async Task UsersWithoutAPasskey_ShareTheEmptyUserHandle()
    {
        var handles = await _scenario.Host.QueryAsync(db =>
            db.Set<UserEntity>().Select(u => u.WebAuthnUserHandle).ToListAsync()
        );

        Assert.All(handles, Assert.Null);
        Assert.True(handles.Count > 1);
    }

    [Fact]
    public async Task DeletingAUser_RemovesTheirPasskeysChallengesAndRecoveryCodes()
    {
        await RegisterPasskeyAsync(_scenario.OutsiderUsername);

        var deleted = await _scenario.Host.WithScopeAsync(async services =>
        {
            var authentication = services.GetRequiredService<IAuthenticationService>();
            var signIn = await authentication.SignInAsync(
                new SignInRequest(_scenario.OutsiderUsername, IamScenario.Password, "device")
            );
            var start = await authentication.StartPasskeyMfaAsync(
                new StartPasskeyMfaRequest(signIn.MfaChallengeToken!)
            );
            _authenticator.SignCount = 1;
            var verified = await authentication.VerifyMfaAsync(
                new VerifyMfaRequest(
                    signIn.MfaChallengeToken!,
                    null,
                    _authenticator.Assert(FakeAuthenticator.ChallengeOf(start.OptionsJson!))
                )
            );
            Assert.Equal(SignInResultCode.Success, verified.ResultCode);
            var reauthentication = await services
                .GetRequiredService<IMfaService>()
                .StartPasskeyReauthenticationAsync();
            Assert.Equal(StartPasskeyVerificationResultCode.Success, reauthentication.ResultCode);
            return await services
                .GetRequiredService<IDeregistrationService>()
                .DeregisterUserAsync();
        });

        var userId = _scenario.OutsiderUserId;
        var left = await _scenario.Host.QueryAsync(async db =>
            await db.Set<PasskeyEntity>().CountAsync(p => p.UserId == userId)
            + await db.Set<PasskeyChallengeEntity>().CountAsync(c => c.UserId == userId)
            + await db.Set<RecoveryCodeEntity>().CountAsync(r => r.UserId == userId)
        );
        Assert.Equal(DeregisterUserResultCode.Success, deleted.ResultCode);
        Assert.Equal(0, left);
    }
}
