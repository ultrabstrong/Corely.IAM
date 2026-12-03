using Corely.DataAccess.EntityFramework.Configurations;
using Corely.IAM.DataAccess;
using Corely.IAM.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Corely.IAM.IntegrationTests.Providers;

public sealed class ProviderTestHost(ProviderContainer container) : IAsyncLifetime
{
    private readonly string _database = $"corely_iam_{Guid.NewGuid():N}";
    private ServiceProvider? _serviceProvider;

    public TestTimeProvider TimeProvider { get; } =
        new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));

    public DatabaseProvider Provider => container.Provider;

    public IServiceScopeFactory ScopeFactory =>
        _serviceProvider!.GetRequiredService<IServiceScopeFactory>();

    public ValueTask InitializeAsync()
    {
        var connectionString = container.ConnectionStringFor(_database);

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
                    ["SecurityOptions:ApiKeysEnabled"] = "true",
                    ["SecurityOptions:ApiKeyResourceTypes:0"] = "user",
                }
            )
            .Build();

        services.AddIAMServices(
            IAMOptions.Create(
                configuration,
                new TestSecurityConfigurationProvider(),
                _ => CreateEFConfiguration(connectionString)
            )
        );

        services.RemoveAll<TimeProvider>();
        services.AddSingleton<TimeProvider>(TimeProvider);

        _serviceProvider = services.BuildServiceProvider();
        return ValueTask.CompletedTask;
    }

    private IEFConfiguration CreateEFConfiguration(string connectionString) =>
        container.Provider switch
        {
            DatabaseProvider.MsSql => new TestMsSqlConfiguration(connectionString),
            DatabaseProvider.MySql => new TestMySqlConfiguration(
                connectionString,
                TestMySqlConfiguration.MYSQL_MIGRATIONS_ASSEMBLY
            ),
            _ => throw new NotSupportedException($"Unsupported provider {container.Provider}."),
        };

    public Task MigrateAsync() =>
        WithScopeAsync(services =>
            services.GetRequiredService<IamDbContext>().Database.MigrateAsync()
        );

    public Task<string> GenerateIdempotentScriptAsync() =>
        WithScopeAsync(services =>
            Task.FromResult(
                services
                    .GetRequiredService<IamDbContext>()
                    .GetService<IMigrator>()
                    .GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent)
            )
        );

    public string ConnectionStringFor(string database) => container.ConnectionStringFor(database);

    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        using var scope = _serviceProvider!.CreateScope();
        return await work(scope.ServiceProvider);
    }

    public async Task WithScopeAsync(Func<IServiceProvider, Task> work)
    {
        using var scope = _serviceProvider!.CreateScope();
        await work(scope.ServiceProvider);
    }

    internal Task<T> QueryAsync<T>(Func<IamDbContext, Task<T>> query) =>
        WithScopeAsync(services => query(services.GetRequiredService<IamDbContext>()));

    public async ValueTask DisposeAsync()
    {
        if (_serviceProvider is null)
            return;

        await WithScopeAsync(services =>
            services.GetRequiredService<IamDbContext>().Database.EnsureDeletedAsync()
        );
        await _serviceProvider.DisposeAsync();
    }
}
