using Corely.IAM.DataAccess;

namespace Corely.IAM.DataAccessMigrations.Sqlite;

internal static class SqliteIamDbContextFactory
{
    public static IamDbContext Create(string connectionString, string? historyTable = null) =>
        new(new EFSqliteConfiguration(connectionString, historyTable));
}
