using Corely.DataAccess.EntityFramework.Configurations;
using Corely.IAM.DataAccess;
using Corely.Security.Hashing;
using Corely.Security.Hashing.Factories;
using Corely.Security.Hashing.Providers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Corely.IAM.IntegrationTests.Infrastructure;

public sealed class IamTestHost : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _serviceProvider;

    public TestTimeProvider TimeProvider { get; } =
        new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));

    public IamTestHost(
        Action<IAMOptions>? configureOptions = null,
        IReadOnlyDictionary<string, string?>? configurationOverrides = null,
        Action<IServiceCollection>? configureServices = null
    )
    {
        _connection.Open();

        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddProvider(NullLoggerProvider.Instance);
        });

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["SecurityOptions:AuthTokenTtlSeconds"] = "3600",
                    ["SecurityOptions:AuthSessionTtlSeconds"] = "604800",
                    ["SecurityOptions:MaxLoginAttempts"] = "5",
                    ["SecurityOptions:MfaChallengeTimeoutSeconds"] = "300",
                }
            )
            .AddInMemoryCollection(configurationOverrides ?? new Dictionary<string, string?>())
            .Build();

        var options = IAMOptions.Create(
            configuration,
            new TestSecurityConfigurationProvider(),
            _ => new SqliteEFConfiguration(_connection)
        );
        configureOptions?.Invoke(options);

        services.AddIAMServices(options);

        services.RemoveAll<TimeProvider>();
        services.AddSingleton<TimeProvider>(TimeProvider);
        configureServices?.Invoke(services);

        _serviceProvider = services.BuildServiceProvider();

        _serviceProvider
            .GetRequiredService<IHashProviderFactory>()
            .UpdateProvider(HashConstants.PBKDF2_SHA256_CODE, new Pbkdf2HashProvider(1000));

        CreateSchema();
    }

    private void CreateSchema()
    {
        using var scope = _serviceProvider.CreateScope();
        scope.ServiceProvider.GetRequiredService<IamDbContext>().Database.EnsureCreated();
    }

    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        using var scope = _serviceProvider.CreateScope();
        return await work(scope.ServiceProvider);
    }

    public async Task WithScopeAsync(Func<IServiceProvider, Task> work)
    {
        using var scope = _serviceProvider.CreateScope();
        await work(scope.ServiceProvider);
    }

    internal Task<T> QueryAsync<T>(Func<IamDbContext, Task<T>> query) =>
        WithScopeAsync(services => query(services.GetRequiredService<IamDbContext>()));

    internal Task RevokeTheSessionAsEachTokenJoinsItAsync() =>
        QueryAsync(db =>
            db.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER revoke_session_as_token_joins BEFORE INSERT ON AuthTokens "
                    + "BEGIN UPDATE AuthTokens SET RevokedUtc = NEW.IssuedUtc "
                    + "WHERE SessionId = NEW.SessionId AND RevokedUtc IS NULL; END"
            )
        );

    public void Dispose()
    {
        _serviceProvider.Dispose();
        _connection.Dispose();
    }
}
