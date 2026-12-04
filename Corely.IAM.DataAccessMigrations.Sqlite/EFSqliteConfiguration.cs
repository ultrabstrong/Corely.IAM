using Corely.DataAccess.EntityFramework.Configurations;
using Corely.IAM.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Corely.IAM.DataAccessMigrations.Sqlite;

internal class EFSqliteConfiguration(string connectionString, string? historyTable = null)
    : EFSqliteConfigurationBase(connectionString)
{
    public override void Configure(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlite(
            connectionString,
            b =>
            {
                b.MigrationsAssembly(typeof(EFSqliteConfiguration).Assembly.GetName().Name);
                b.MigrationsHistoryTable(
                    historyTable ?? IamDbContext.DEFAULT_MIGRATIONS_HISTORY_TABLE
                );
            }
        );
    }
}
