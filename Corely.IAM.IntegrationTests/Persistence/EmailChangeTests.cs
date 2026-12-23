using Corely.IAM.EmailVerifications.Entities;
using Corely.IAM.EmailVerifications.Models;
using Corely.IAM.EmailVerifications.Providers;
using Corely.IAM.IntegrationTests.Infrastructure;
using Corely.IAM.Models;
using Corely.IAM.Security.Models;
using Corely.IAM.Services;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Corely.IAM.IntegrationTests.Persistence;

public sealed class EmailChangeTests : IDisposable
{
    private const string USERNAME = "owner";
    private const string EMAIL = "owner@example.com";
    private const string NEW_EMAIL = "new.address@example.com";
    private const string PASSWORD = "Test1234!";

    private readonly CapturingSender _sender = new();
    private readonly IamTestHost _host;

    public EmailChangeTests()
    {
        _host = new IamTestHost(configureServices: services =>
            services.AddSingleton<IEmailVerificationSender>(_sender)
        );
    }

    public void Dispose() => _host.Dispose();

    private Task<UserEntity> UserAsync() =>
        _host.QueryAsync(db => db.Set<UserEntity>().AsNoTracking().SingleAsync());

    [Fact]
    public async Task AnEmailChange_StoresThePendingLink_ThenSwapsTheRow_WhenItIsOpened()
    {
        var registered = await _host.WithScopeAsync(services =>
            services
                .GetRequiredService<IRegistrationService>()
                .RegisterUserAsync(new RegisterUserRequest(USERNAME, EMAIL, PASSWORD))
        );
        await _host.QueryAsync(db =>
            db.Set<UserEntity>()
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.EmailVerifiedUtc, DateTime.UnixEpoch))
        );

        var requested = await _host.WithScopeAsync(async services =>
        {
            await services
                .GetRequiredService<IAuthenticationService>()
                .SignInAsync(new SignInRequest(USERNAME, PASSWORD, "device"));
            return await services
                .GetRequiredService<IModificationService>()
                .ModifyUserAsync(
                    new UpdateUserRequest(registered.CreatedUserId, "renamed", NEW_EMAIL)
                    {
                        Proof = new AccountKeyProof(PASSWORD, null),
                    }
                );
        });
        var pending = await UserAsync();
        var opened = await _host.WithScopeAsync(services =>
            services
                .GetRequiredService<IEmailVerificationService>()
                .VerifyEmailAsync(new VerifyEmailRequest(_sender.LastToken!))
        );
        var changed = await UserAsync();
        var link = await _host.QueryAsync(db =>
            db.Set<EmailVerificationEntity>().AsNoTracking().SingleAsync(v => v.Email == NEW_EMAIL)
        );

        Assert.Equal(ModifyResultCode.EmailConfirmationPending, requested.ResultCode);
        Assert.Equal(EMAIL, pending.Email);
        Assert.Equal("renamed", pending.Username);
        Assert.Equal(DateTime.UnixEpoch, pending.EmailVerifiedUtc);
        Assert.Equal(VerifyEmailResultCode.Success, opened.ResultCode);
        Assert.Equal(NEW_EMAIL, changed.Email);
        Assert.Equal("renamed", changed.Username);
        Assert.NotEqual(DateTime.UnixEpoch, changed.EmailVerifiedUtc);
        Assert.NotNull(link.CompletedUtc);
        Assert.Null(link.InvalidatedUtc);
    }

    private sealed class CapturingSender : IEmailVerificationSender
    {
        public string? LastToken { get; private set; }

        public Task<EmailVerificationSendResult> SendAsync(EmailVerificationDelivery delivery)
        {
            LastToken = delivery.Token;
            return Task.FromResult(
                new EmailVerificationSendResult(EmailVerificationSendResultCode.Sent)
            );
        }
    }
}
