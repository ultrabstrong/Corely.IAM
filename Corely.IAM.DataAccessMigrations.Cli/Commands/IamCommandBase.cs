using Corely.IAM.DataAccessMigrations.Cli.Attributes;
using Corely.IAM.DataAccessMigrations.Cli.Iam;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Corely.IAM.DataAccessMigrations.Cli.Commands;

internal abstract class IamCommandBase(string name, string description)
    : DbCommandBase(name, description)
{
    protected const string SYSTEM_KEY_VARIABLE = "CORELY_IAM_SYSTEM_KEY";

    [Option(
        "-k",
        "--system-key",
        Description = $"The app's system encryption key (hex). Falls back to {SYSTEM_KEY_VARIABLE}."
    )]
    private string SystemKey { get; init; } = null!;

    protected bool TryResolveSystemKey(out string systemKey)
    {
        systemKey = string.IsNullOrWhiteSpace(SystemKey)
            ? Environment.GetEnvironmentVariable(SYSTEM_KEY_VARIABLE) ?? string.Empty
            : SystemKey;
        if (!string.IsNullOrWhiteSpace(systemKey))
            return true;

        Error($"Pass --system-key, or set {SYSTEM_KEY_VARIABLE}: the app's system key.");
        return false;
    }

    protected static ServiceProvider BuildIamServices(
        DatabaseProvider provider,
        string connectionString,
        string systemKey,
        IConfiguration settings
    )
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddIAMServices(
            IAMOptions.Create(
                settings,
                new SystemKeyConfigurationProvider(systemKey),
                _ =>
                    provider switch
                    {
                        DatabaseProvider.MsSql => new MsSqlEFConfiguration(connectionString),
                        DatabaseProvider.MySql => new MySqlEFConfiguration(connectionString),
                        DatabaseProvider.Sqlite => new SqliteEFConfiguration(connectionString),
                        _ => throw new NotSupportedException($"Unsupported provider: {provider}"),
                    }
            )
        );
        return services.BuildServiceProvider();
    }
}
