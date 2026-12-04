using Corely.DataAccess.EntityFramework.Configurations;
using Corely.IAM.DataAccess;
using Corely.IAM.IntegrationTests.Infrastructure;
using Corely.IAM.Models;
using Corely.IAM.Services;
using Corely.Security.Hashing;
using Corely.Security.Hashing.Factories;
using Corely.Security.Hashing.Providers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Corely.IAM.IntegrationTests.Providers;

public sealed class SqliteMigrationTests : IAsyncLifetime
{
    private const string MIGRATIONS_ASSEMBLY = "Corely.IAM.DataAccessMigrations.Sqlite";
    private const string Password = "Test1234";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private ServiceProvider _services = null!;

    public async ValueTask InitializeAsync()
    {
        await _connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddProvider(NullLoggerProvider.Instance);
        });
        services.AddIAMServices(
            IAMOptions.Create(
                new ConfigurationBuilder()
                    .AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["SecurityOptions:AuthTokenTtlSeconds"] = "3600",
                            ["SecurityOptions:AuthSessionTtlSeconds"] = "604800",
                            ["SecurityOptions:MaxLoginAttempts"] = "5",
                        }
                    )
                    .Build(),
                new TestSecurityConfigurationProvider(),
                _ => new MigratedSqliteConfiguration(_connection)
            )
        );
        _services = services.BuildServiceProvider();
        _services
            .GetRequiredService<IHashProviderFactory>()
            .UpdateProvider(HashConstants.PBKDF2_SHA256_CODE, new Pbkdf2HashProvider(1000));

        using var scope = _services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IamDbContext>().Database.MigrateAsync();
    }

    [Fact]
    public async Task Migrations_LeaveNothingPending()
    {
        using var scope = _services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<IamDbContext>().Database;

        Assert.NotEmpty(await database.GetAppliedMigrationsAsync());
        Assert.Empty(await database.GetPendingMigrationsAsync());
    }

    [Fact]
    public void Migrations_DescribeTheCurrentModel()
    {
        using var scope = _services.CreateScope();

        Assert.False(
            scope
                .ServiceProvider.GetRequiredService<IamDbContext>()
                .Database.HasPendingModelChanges()
        );
    }

    [Fact]
    public async Task RegistrationAndSignIn_WorkOnTheMigratedSchema()
    {
        using (var scope = _services.CreateScope())
        {
            var registered = await scope
                .ServiceProvider.GetRequiredService<IRegistrationService>()
                .RegisterUserAsync(
                    new RegisterUserRequest("sqlite-owner", "owner@example.com", Password)
                );
            Assert.Equal(RegisterUserResultCode.Success, registered.ResultCode);
        }

        using (var scope = _services.CreateScope())
        {
            var signedIn = await scope
                .ServiceProvider.GetRequiredService<IAuthenticationService>()
                .SignInAsync(new SignInRequest("sqlite-owner", Password, "device"));
            Assert.Equal(SignInResultCode.Success, signedIn.ResultCode);
        }
    }

    [Fact]
    public async Task Username_InAnotherCase_IsRefusedAsTheSameUser()
    {
        Assert.Equal(
            RegisterUserResultCode.Success,
            await RegisterAsync("sqlite-owner", "owner@example.com")
        );

        Assert.NotEqual(
            RegisterUserResultCode.Success,
            await RegisterAsync("SQLITE-Owner", "someone-else@example.com")
        );
        Assert.Equal(1, await CountUsersAsync());
    }

    [Fact]
    public async Task Email_InAnotherCase_IsRefusedAsTheSameEmail()
    {
        Assert.Equal(
            RegisterUserResultCode.Success,
            await RegisterAsync("first-user", "Owner@Example.com")
        );

        Assert.NotEqual(
            RegisterUserResultCode.Success,
            await RegisterAsync("second-user", "OWNER@example.COM")
        );
        Assert.Equal(1, await CountUsersAsync());
    }

    [Fact]
    public async Task SignIn_IgnoresTheUsernamesCase_AsOnSqlServer()
    {
        Assert.Equal(
            RegisterUserResultCode.Success,
            await RegisterAsync("sqlite-owner", "owner@example.com")
        );

        using var scope = _services.CreateScope();
        var signedIn = await scope
            .ServiceProvider.GetRequiredService<IAuthenticationService>()
            .SignInAsync(new SignInRequest("SQLite-OWNER", Password, "device"));
        Assert.Equal(SignInResultCode.Success, signedIn.ResultCode);
    }

    private async Task<RegisterUserResultCode> RegisterAsync(string username, string email)
    {
        using var scope = _services.CreateScope();
        var registered = await scope
            .ServiceProvider.GetRequiredService<IRegistrationService>()
            .RegisterUserAsync(new RegisterUserRequest(username, email, Password));
        return registered.ResultCode;
    }

    private async Task<int> CountUsersAsync()
    {
        using var scope = _services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IamDbContext>().Users.CountAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private sealed class MigratedSqliteConfiguration(SqliteConnection connection)
        : EFSqliteConfigurationBase(connection.ConnectionString)
    {
        public override void Configure(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder.UseSqlite(connection, b => b.MigrationsAssembly(MIGRATIONS_ASSEMBLY));
    }
}
