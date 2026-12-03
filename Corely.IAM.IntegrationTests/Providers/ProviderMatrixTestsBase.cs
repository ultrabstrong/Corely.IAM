using System.Text.RegularExpressions;
using Corely.IAM.Accounts.Entities;
using Corely.IAM.ApiKeys.Models;
using Corely.IAM.DataAccess;
using Corely.IAM.Groups.Entities;
using Corely.IAM.IdentityProviders.Enums;
using Corely.IAM.IntegrationTests.Infrastructure;
using Corely.IAM.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Permissions;
using Corely.IAM.Permissions.Entities;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Permissions.Processors;
using Corely.IAM.Platform;
using Corely.IAM.Platform.Entities;
using Corely.IAM.Platform.Mappers;
using Corely.IAM.Platform.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Providers;
using Corely.IAM.Services;
using Corely.IAM.Users.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SupportGroup = Corely.IAM.Groups.Models.Group;

namespace Corely.IAM.IntegrationTests.Providers;

public abstract class ProviderMatrixTestsBase(ProviderTestHost host) : IAsyncLifetime
{
    public const string COLLECTION = "Provider matrix";
    private const string Password = "Test1234";

    private Guid _ownerUserId;
    private Guid _accountId;
    private Guid _roleId;

    protected ProviderTestHost Host { get; } = host;

    public async ValueTask InitializeAsync()
    {
        if (DockerAvailability.UnavailableReason is not null)
            return;

        await Host.InitializeAsync();
        await Host.MigrateAsync();
        await SeedAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (DockerAvailability.UnavailableReason is null)
            await Host.DisposeAsync();
    }

    [RequiresDockerFact]
    public async Task MigrationsApplyCleanly()
    {
        var applied = await Host.QueryAsync(db => db.Database.GetAppliedMigrationsAsync());

        Assert.NotEmpty(applied);
    }

    [RequiresDockerFact]
    public async Task NoPendingMigrationsRemain()
    {
        var pending = await Host.QueryAsync(db => db.Database.GetPendingMigrationsAsync());

        Assert.Empty(pending);
    }

    [RequiresDockerFact]
    public async Task RegistrationAndSignInWorkEndToEnd()
    {
        var result = await Host.WithScopeAsync(services =>
            services
                .GetRequiredService<IAuthenticationService>()
                .SignInAsync(new SignInRequest("provider-owner", Password, "device"))
        );

        Assert.Equal(SignInResultCode.Success, result.ResultCode);
    }

    [RequiresDockerFact]
    public async Task DeletingARoleWithPermissions_DoesNotViolateForeignKeys()
    {
        var result = await ActAsOwnerAsync(services =>
            services
                .GetRequiredService<IDeregistrationService>()
                .DeregisterRoleAsync(new DeregisterRoleRequest(_roleId, _accountId))
        );

        Assert.Equal(DeregisterRoleResultCode.Success, result.ResultCode);
    }

    [RequiresDockerFact]
    public async Task SetBasedUpdatesTranslate()
    {
        await Host.WithScopeAsync(async services =>
        {
            var result = await services
                .GetRequiredService<IAuthenticationService>()
                .SignInAsync(new SignInRequest("provider-owner", Password, "second-device"));
            Assert.Equal(SignInResultCode.Success, result.ResultCode);
        });

        await ActAsOwnerAsync(async services =>
        {
            await services.GetRequiredService<IAuthenticationService>().SignOutAllAsync();
            return true;
        });

        var active = await Host.QueryAsync(db =>
            db.AuthTokens.AsNoTracking()
                .CountAsync(t => t.UserId == _ownerUserId && t.RevokedUtc == null)
        );

        Assert.Equal(0, active);
    }

    [RequiresDockerFact]
    public async Task AuthorizationResolvesAgainstRealProviderSql()
    {
        var authorized = await ActAsOwnerAsync(services =>
            services
                .GetRequiredService<IAuthorizationProvider>()
                .IsAuthorizedAsync(AuthAction.Read, Role.RESOURCE_TYPE, _roleId)
        );

        Assert.True(authorized, "The account owner must resolve as authorized on any provider.");
    }

    [RequiresDockerFact]
    public async Task PlatformSecuritySettingsRoundTrip()
    {
        var settings = SecurityPolicy.Default with
        {
            MaxLoginAttempts = 7,
            RequireDigit = false,
            NativeSessionTtlSeconds = 31536000,
            NativeSessionIdleTimeoutSeconds = 86400,
            RecordSessionIpAddress = false,
        };
        await Host.QueryAsync(async db =>
        {
            db.PlatformSecuritySettings.Add(settings.ToEntity());
            return await db.SaveChangesAsync();
        });

        var stored = await Host.QueryAsync(db =>
            db.PlatformSecuritySettings.AsNoTracking().SingleAsync()
        );

        Assert.Equal(settings, stored.ToModel());
    }

    [RequiresDockerFact]
    public async Task Migrate_GivesTheDefaultApiKeyLifetime_ForAPlatformRowUpgradedWithZero()
    {
        await Host.QueryAsync(async db =>
        {
            await db.GetService<IMigrator>().MigrateAsync("ApiKeys");
            var p = SecurityPolicy.Default;
            // The columns as they were at ApiKeys, not the current model's, which has gained more.
            return await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO PlatformSecuritySettings (Id, ApiKeyMaxLifetimeDays, ApiKeyResourceTypes, ApiKeysEnabled, AuthSessionIdleTimeoutSeconds, AuthSessionTtlSeconds, AuthTokenTtlSeconds, LockoutCooldownSeconds, MaxLoginAttempts, MfaChallengeTimeoutSeconds, PasswordMaximumLength, PasswordMinimumLength, PlatformAccountApiKeysEnabled, RefreshReuseGraceSeconds, RequireDigit, RequireLowercase, RequireNonAlphanumeric, RequireUppercase, TotpRecoveryCodeCount) VALUES ({PlatformSecuritySettingsEntity.SINGLE_ROW_ID}, {0}, {""}, {p.ApiKeysEnabled}, {p.AuthSessionIdleTimeoutSeconds}, {p.AuthSessionTtlSeconds}, {p.AuthTokenTtlSeconds}, {p.LockoutCooldownSeconds}, {p.MaxLoginAttempts}, {p.MfaChallengeTimeoutSeconds}, {p.PasswordMaximumLength}, {p.PasswordMinimumLength}, {p.PlatformAccountApiKeysEnabled}, {p.RefreshReuseGraceSeconds}, {p.RequireDigit}, {p.RequireLowercase}, {p.RequireNonAlphanumeric}, {p.RequireUppercase}, {p.RecoveryCodeCount})"
            );
        });

        await Host.MigrateAsync();

        Assert.Equal(
            SecurityPolicy.API_KEY_MAX_LIFETIME_DAYS_DEFAULT,
            await Host.QueryAsync(db =>
                db.PlatformSecuritySettings.AsNoTracking()
                    .Select(s => s.ApiKeyMaxLifetimeDays)
                    .SingleAsync()
            )
        );
    }

    [RequiresDockerFact]
    public async Task Migrate_CarriesEveryGoogleLink_IntoFederatedIdentities()
    {
        var linkId = Guid.CreateVersion7();
        var createdUtc = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        await Host.QueryAsync(async db =>
        {
            await db.GetService<IMigrator>().MigrateAsync("AddAccountKeyCompromised");
            return await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO GoogleAuths (Id, UserId, GoogleSubjectId, Email, CreatedUtc) VALUES ({linkId}, {_ownerUserId}, {"google-subject"}, {"owner@gmail.com"}, {createdUtc})"
            );
        });

        await Host.MigrateAsync();

        var migrated = await Host.QueryAsync(db =>
            db.FederatedIdentities.AsNoTracking().SingleAsync(f => f.Id == linkId)
        );
        Assert.Equal(_ownerUserId, migrated.UserId);
        Assert.Equal(IdentityProviderType.Google, migrated.ProviderType);
        Assert.Equal("https://accounts.google.com", migrated.Issuer);
        Assert.Equal("google-subject", migrated.Subject);
        Assert.Equal("owner@gmail.com", migrated.Email);
        Assert.True(migrated.EmailVerified);
    }

    [RequiresDockerFact]
    public async Task Migrate_MovesEveryTotpRecoveryCode_ToItsUser()
    {
        var totpAuthId = Guid.CreateVersion7();
        var codeId = Guid.CreateVersion7();
        var createdUtc = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var usedUtc = createdUtc.AddDays(1);
        await Host.QueryAsync(async db =>
        {
            await db.GetService<IMigrator>().MigrateAsync("AddEmailVerification");
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO TotpAuths (Id, UserId, EncryptedSecret, IsEnabled, CreatedUtc) VALUES ({totpAuthId}, {_ownerUserId}, {"secret"}, {true}, {createdUtc})"
            );
            return await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO TotpRecoveryCodes (Id, TotpAuthId, CodeHash, UsedUtc, CreatedUtc) VALUES ({codeId}, {totpAuthId}, {"hash"}, {usedUtc}, {createdUtc})"
            );
        });

        await Host.MigrateAsync();

        var migrated = await Host.QueryAsync(db =>
            db.RecoveryCodes.AsNoTracking().SingleAsync(c => c.Id == codeId)
        );
        Assert.Equal(_ownerUserId, migrated.UserId);
        Assert.Equal("hash", migrated.CodeHash);
        Assert.Equal(usedUtc, migrated.UsedUtc);
    }

    [RequiresDockerFact]
    public async Task Migrate_ConfirmsTheEmail_OfEveryUserThatAlreadyExisted()
    {
        await Host.QueryAsync(async db =>
        {
            await db.GetService<IMigrator>().MigrateAsync("HashInvitationTokens");
            return 0;
        });

        await Host.MigrateAsync();

        Assert.NotNull(
            await Host.QueryAsync(db =>
                db.Users.AsNoTracking()
                    .Where(u => u.Id == _ownerUserId)
                    .Select(u => u.EmailVerifiedUtc)
                    .SingleAsync()
            )
        );
    }

    [RequiresDockerFact]
    public async Task NullableComparisonsTranslate()
    {
        var exception = await Record.ExceptionAsync(() =>
            Host.QueryAsync(db =>
                db.AuthTokens.AsNoTracking()
                    .Where(t => t.AccountId == _accountId && t.RevokedUtc == null)
                    .ToListAsync()
            )
        );

        Assert.Null(exception);
    }

    [RequiresDockerFact]
    public async Task RenewalRotatesWithinTheSession()
    {
        var signIn = await SignInAsync("renew-device");
        Host.TimeProvider.AdvanceSeconds(60);

        var renewed = await RenewAsync(signIn.RefreshToken!);

        Assert.Equal(RenewAuthTokenResultCode.Success, renewed.ResultCode);
        var rows = await Host.QueryAsync(db =>
            db.AuthTokens.AsNoTracking().Where(t => t.DeviceId == "renew-device").ToListAsync()
        );
        Assert.Equal(2, rows.Count);
        Assert.Single(rows.Select(r => r.SessionId).Distinct());
        Assert.Single(rows.Select(r => r.SessionStartedUtc).Distinct());
        Assert.Equal(
            renewed.AuthTokenId,
            rows.Single(r => r.Id == signIn.AuthTokenId).ReplacedByTokenId
        );
    }

    [RequiresDockerFact]
    public async Task RenewalHonorsTheIdleExpiryToTheSecond()
    {
        var signIn = await SignInAsync("boundary-device");
        Host.TimeProvider.AdvanceSeconds(
            SecurityPolicy.AUTH_SESSION_IDLE_TIMEOUT_SECONDS_DEFAULT - 1
        );
        var justBefore = await RenewAsync(signIn.RefreshToken!);
        Host.TimeProvider.AdvanceSeconds(SecurityPolicy.AUTH_SESSION_IDLE_TIMEOUT_SECONDS_DEFAULT);

        var atExpiry = await RenewAsync(justBefore.RefreshToken!);

        Assert.Equal(RenewAuthTokenResultCode.Success, justBefore.ResultCode);
        Assert.Equal(RenewAuthTokenResultCode.SessionExpiredError, atExpiry.ResultCode);
    }

    [RequiresDockerFact]
    public async Task ParallelRenewalsOfOneToken_LetExactlyOneWin()
    {
        var signIn = await SignInAsync("race-device");
        Host.TimeProvider.AdvanceSeconds(60);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => Task.Run(() => RenewAsync(signIn.RefreshToken!)))
        );

        Assert.Single(results, r => r.ResultCode == RenewAuthTokenResultCode.Success);
        Assert.All(
            results.Where(r => r.ResultCode != RenewAuthTokenResultCode.Success),
            r =>
                Assert.Equal(RenewAuthTokenResultCode.RefreshTokenAlreadyRotatedError, r.ResultCode)
        );
        var active = await Host.QueryAsync(db =>
            db.AuthTokens.AsNoTracking()
                .CountAsync(t => t.DeviceId == "race-device" && t.RevokedUtc == null)
        );
        Assert.Equal(1, active);
    }

    [RequiresDockerFact]
    public async Task OAuthCodeRedemption_LetsExactlyOneWin_AndEndsEverySessionOfACodePresentedTwice()
    {
        const string verifier = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
        var code = await ActAsOwnerAsync(async services =>
        {
            var issued = await services
                .GetRequiredService<IOpenIdProviderService>()
                .IssueOAuthAuthorizationCodeAsync(
                    new IssueOAuthAuthorizationCodeRequest(
                        "app",
                        "com.example.app:/cb",
                        "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM",
                        [],
                        null
                    )
                );
            Assert.Equal(IssueOAuthAuthorizationCodeResultCode.Success, issued.ResultCode);
            return issued.Code!;
        });

        var results = await Task.WhenAll(
            Enumerable
                .Range(0, 8)
                .Select(_ =>
                    Task.Run(() =>
                        Host.WithScopeAsync(services =>
                            services
                                .GetRequiredService<IOpenIdProviderService>()
                                .RedeemOAuthAuthorizationCodeAsync(
                                    new RedeemOAuthAuthorizationCodeRequest(
                                        code,
                                        "app",
                                        "com.example.app:/cb",
                                        verifier,
                                        "https://auth.example.com"
                                    )
                                )
                        )
                    )
                )
        );

        Assert.Single(results, r => r.ResultCode == RedeemOAuthAuthorizationCodeResultCode.Success);
        var activeSessions = await Host.QueryAsync(db =>
            db.AuthTokens.AsNoTracking()
                .CountAsync(t => t.OAuthClientId == "app" && t.RevokedUtc == null)
        );
        Assert.Equal(0, activeSessions);
    }

    [RequiresDockerFact]
    public async Task IssuerKeyFirstUse_LetsExactlyOneWin()
    {
        var sets = await Task.WhenAll(
            Enumerable
                .Range(0, 6)
                .Select(_ =>
                    Task.Run(() =>
                        Host.WithScopeAsync(services =>
                            services
                                .GetRequiredService<IOpenIdProviderService>()
                                .GetIssuerJsonWebKeySetAsync()
                        )
                    )
                )
        );

        Assert.All(sets, set => Assert.Single(set.Keys));
        Assert.Single(sets.Select(set => set.Keys.Single().Modulus).Distinct());
        Assert.Equal(
            1,
            await Host.QueryAsync(db => db.Set<IssuerAsymmetricKeyEntity>().CountAsync())
        );
    }

    [RequiresDockerFact]
    public async Task ExpiredTokenCleanupTranslates()
    {
        await SignInAsync("cleanup-device");
        Host.TimeProvider.AdvanceSeconds(
            SecurityPolicy.AUTH_SESSION_IDLE_TIMEOUT_SECONDS_DEFAULT + 1
        );

        var result = await Host.WithScopeAsync(services =>
        {
            var authentication = services.GetRequiredService<IAuthenticationService>();
            authentication.AuthenticateAsSystem("cleanup");
            return authentication.DeleteExpiredAuthTokensAsync();
        });

        Assert.Equal(DeleteExpiredAuthTokensResultCode.Success, result.ResultCode);
        var remaining = await Host.QueryAsync(db =>
            db.AuthTokens.AsNoTracking().CountAsync(t => t.DeviceId == "cleanup-device")
        );
        Assert.Equal(0, remaining);
    }

    [RequiresDockerFact]
    public async Task ApiKeysExchangeAndLoadPermissions_AndTheirRolesStayDeletable()
    {
        var created = await ActAsOwnerAsync(services =>
            services
                .GetRequiredService<IRegistrationService>()
                .RegisterApiKeyAsync(new RegisterApiKeyRequest("provider-key", _accountId))
        );
        var assigned = await ActAsOwnerAsync(services =>
            services
                .GetRequiredService<IRegistrationService>()
                .RegisterRolesWithApiKeyAsync(
                    new RegisterRolesWithApiKeyRequest(
                        [_roleId],
                        created.CreatedApiKeyId,
                        _accountId
                    )
                )
        );

        var canReadUsers = await Host.WithScopeAsync(async services =>
        {
            var signIn = await services
                .GetRequiredService<IAuthenticationService>()
                .SignInWithApiKeyAsync(new SignInWithApiKeyRequest(created.Key!, "key-device"));
            Assert.Equal(SignInResultCode.Success, signIn.ResultCode);
            return await services
                .GetRequiredService<IAuthorizationProvider>()
                .IsAuthorizedAsync(AuthAction.Read, User.RESOURCE_TYPE);
        });
        var roleDeleted = await ActAsOwnerAsync(services =>
            services
                .GetRequiredService<IDeregistrationService>()
                .DeregisterRoleAsync(new DeregisterRoleRequest(_roleId, _accountId))
        );

        Assert.Equal(CreateApiKeyResultCode.Success, created.ResultCode);
        Assert.Equal(AssignRolesToApiKeyResultCode.Success, assigned.ResultCode);
        Assert.True(canReadUsers);
        Assert.Equal(DeregisterRoleResultCode.Success, roleDeleted.ResultCode);
    }

    [RequiresDockerFact]
    public async Task PlatformDefaultsStartup_CompletesWithoutError_ForTwoInstancesStartingTogether()
    {
        await Host.QueryAsync(db =>
            db.Set<AccountEntity>()
                .Where(a => a.Id == _accountId)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsPlatformAccount, true))
        );
        var logger = new RecordingLogger<PlatformDefaultsStartup>();

        await StartTogetherAsync(() => new PlatformDefaultsStartup(Host.ScopeFactory, logger));

        Assert.DoesNotContain(logger.Entries, e => e.Level >= LogLevel.Warning);
        Assert.Equal(
            1,
            await Host.QueryAsync(db =>
                db.Set<GroupEntity>()
                    .CountAsync(g =>
                        g.AccountId == _accountId
                        && g.Name == SupportGroup.ACCOUNT_SUPPORT_GROUP_NAME
                    )
            )
        );
        Assert.Equal(
            0,
            await Host.WithScopeAsync(services =>
                services
                    .GetRequiredService<IPlatformService>()
                    .CompletePlatformOwnerPermissionsAsync()
            )
        );
        Assert.Equal(
            0,
            await Host.WithScopeAsync(services =>
                services.GetRequiredService<PlatformSupportDefaults>().CompleteAsync()
            )
        );
    }

    [RequiresDockerFact]
    public async Task OwnerDefaultsStartup_CompletesWithoutError_ForTwoInstancesStartingTogether()
    {
        await Host.QueryAsync(async db =>
        {
            var defaults = await db.Set<PermissionEntity>()
                .Include(p => p.Roles)
                .Where(p => p.AccountId == _accountId && p.IsSystemDefined)
                .ToListAsync();
            foreach (var permission in defaults)
            {
                permission.Roles!.Clear();
                db.Remove(permission);
            }
            return await db.SaveChangesAsync();
        });
        var logger = new RecordingLogger<OwnerDefaultsStartup>();

        await StartTogetherAsync(() => new OwnerDefaultsStartup(Host.ScopeFactory, logger));

        Assert.DoesNotContain(logger.Entries, e => e.Level >= LogLevel.Warning);
        Assert.Equal(
            0,
            await Host.WithScopeAsync(services =>
                services
                    .GetRequiredService<IPermissionProcessor>()
                    .CreateMissingOwnerDefaultsAsync()
            )
        );
    }

    private static Task StartTogetherAsync(Func<IHostedService> startup) =>
        Task.WhenAll(
            Enumerable
                .Range(0, 2)
                .Select(_ => startup())
                .Select(s => Task.Run(() => s.StartAsync(CancellationToken.None)))
        );

    private Task<SignInResult> SignInAsync(string deviceId) =>
        Host.WithScopeAsync(services =>
            services
                .GetRequiredService<IAuthenticationService>()
                .SignInAsync(new SignInRequest("provider-owner", Password, deviceId))
        );

    private Task<RenewAuthTokenResult> RenewAsync(string refreshToken) =>
        Host.WithScopeAsync(services =>
            services
                .GetRequiredService<IAuthenticationService>()
                .RenewAuthTokenAsync(new RenewAuthTokenRequest(refreshToken))
        );

    private async Task SeedAsync()
    {
        _ownerUserId = await Host.WithScopeAsync(async services =>
        {
            var result = await services
                .GetRequiredService<IRegistrationService>()
                .RegisterUserAsync(
                    new RegisterUserRequest("provider-owner", "owner@example.com", Password)
                );
            Assert.Equal(RegisterUserResultCode.Success, result.ResultCode);
            return result.CreatedUserId;
        });

        _accountId = await Host.WithScopeAsync(async services =>
        {
            var signIn = await services
                .GetRequiredService<IAuthenticationService>()
                .SignInAsync(new SignInRequest("provider-owner", Password, "seed-device"));
            Assert.Equal(SignInResultCode.Success, signIn.ResultCode);

            var account = await services
                .GetRequiredService<IRegistrationService>()
                .RegisterAccountAsync(new RegisterAccountRequest("Provider", _ownerUserId));
            Assert.Equal(RegisterAccountResultCode.Success, account.ResultCode);
            return account.CreatedAccountId;
        });

        _roleId = await ActAsOwnerAsync(async services =>
        {
            var registration = services.GetRequiredService<IRegistrationService>();

            var role = await registration.RegisterRoleAsync(
                new RegisterRoleRequest("Provider Role", _accountId)
            );
            Assert.Equal(CreateRoleResultCode.Success, role.ResultCode);

            var permission = await registration.RegisterPermissionAsync(
                new RegisterPermissionRequest(
                    _accountId,
                    User.RESOURCE_TYPE,
                    Guid.Empty,
                    Read: true
                )
            );
            Assert.Equal(CreatePermissionResultCode.Success, permission.ResultCode);

            var assignment = await registration.RegisterPermissionsWithRoleAsync(
                new RegisterPermissionsWithRoleRequest(
                    [permission.CreatedPermissionId],
                    role.CreatedRoleId,
                    _accountId
                )
            );
            Assert.Equal(AssignPermissionsToRoleResultCode.Success, assignment.ResultCode);

            return role.CreatedRoleId;
        });
    }

    private Task<T> ActAsOwnerAsync<T>(Func<IServiceProvider, Task<T>> work) =>
        Host.WithScopeAsync(async services =>
        {
            var authentication = services.GetRequiredService<IAuthenticationService>();
            var signIn = await authentication.SignInAsync(
                new SignInRequest("provider-owner", Password, "act-device")
            );
            Assert.Equal(SignInResultCode.Success, signIn.ResultCode);

            var switched = await authentication.SwitchAccountAsync(
                new SwitchAccountRequest(_accountId)
            );
            Assert.Equal(SignInResultCode.Success, switched.ResultCode);

            return await work(services);
        });
}

[Collection(ProviderMatrixTestsBase.COLLECTION)]
public class MsSqlProviderMatrixTests(MsSqlProviderContainer container)
    : ProviderMatrixTestsBase(new ProviderTestHost(container)),
        IClassFixture<MsSqlProviderContainer>
{
    private const string SCRIPT_DATABASE = "corely_iam_script";

    [RequiresDockerFact]
    public async Task IdempotentScript_AppliesAndReapplies_ForAnEmptyDatabase()
    {
        var script = await Host.GenerateIdempotentScriptAsync();
        await ExecuteAsync(
            Host.ConnectionStringFor("master"),
            $"CREATE DATABASE [{SCRIPT_DATABASE}]"
        );
        var connectionString = Host.ConnectionStringFor(SCRIPT_DATABASE);

        await ApplyScriptAsync(connectionString, script);
        await ApplyScriptAsync(connectionString, script);

        Assert.Equal(
            1,
            await ScalarAsync(
                connectionString,
                "SELECT CASE WHEN OBJECT_ID('AuthTokens') IS NOT NULL "
                    + "AND OBJECT_ID('ApiKeys') IS NOT NULL "
                    + "AND OBJECT_ID('UserAuthTokens') IS NULL THEN 1 ELSE 0 END"
            )
        );
    }

    private static async Task ApplyScriptAsync(string connectionString, string script)
    {
        foreach (
            var batch in Regex
                .Split(script, @"^\s*GO\s*$", RegexOptions.Multiline)
                .Where(b => !string.IsNullOrWhiteSpace(b))
        )
            await ExecuteAsync(connectionString, batch);
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<int> ScalarAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        return (int)(await command.ExecuteScalarAsync())!;
    }
}

[Collection(ProviderMatrixTestsBase.COLLECTION)]
public class MySqlProviderMatrixTests(MySqlProviderContainer container)
    : ProviderMatrixTestsBase(new ProviderTestHost(container)),
        IClassFixture<MySqlProviderContainer>;
