using System.Data.Common;
using DotNet.Testcontainers.Containers;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;
using Testcontainers.MySql;

namespace Corely.IAM.IntegrationTests.Providers;

public abstract class ProviderContainer(DatabaseProvider provider) : IAsyncLifetime
{
    private const string MSSQL_IMAGE = "mcr.microsoft.com/mssql/server:2022-latest";
    private const string MYSQL_IMAGE = "mysql:8.0";

    private IDatabaseContainer? _container;

    public DatabaseProvider Provider => provider;

    public async ValueTask InitializeAsync()
    {
        if (DockerAvailability.UnavailableReason is not null)
            return;

        _container = provider switch
        {
            DatabaseProvider.MsSql => new MsSqlBuilder(MSSQL_IMAGE).Build(),
            DatabaseProvider.MySql => new MySqlBuilder(MYSQL_IMAGE).WithUsername("root").Build(),
            _ => throw new NotSupportedException($"Unsupported provider {provider}."),
        };
        await _container.StartAsync();
    }

    public string ConnectionStringFor(string database)
    {
        var connectionString = _container!.GetConnectionString();
        if (provider == DatabaseProvider.MsSql)
            return new SqlConnectionStringBuilder(connectionString)
            {
                InitialCatalog = database,
            }.ConnectionString;

        var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
        builder["Database"] = database;
        return builder.ConnectionString;
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
            await _container.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}

public sealed class MsSqlProviderContainer() : ProviderContainer(DatabaseProvider.MsSql);

public sealed class MySqlProviderContainer() : ProviderContainer(DatabaseProvider.MySql);
