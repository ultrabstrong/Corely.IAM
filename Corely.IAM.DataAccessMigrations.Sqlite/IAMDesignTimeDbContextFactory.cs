using Corely.IAM.DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Corely.IAM.DataAccessMigrations.Sqlite;

internal class IAMDesignTimeDbContextFactory : IDesignTimeDbContextFactory<IamDbContext>
{
    public const string DESIGN_TIME_MARKER = "designtimeonly";

    public const string DESIGN_TIME_CONNECTION_STRING = $"Data Source={DESIGN_TIME_MARKER}.db";

    public IamDbContext CreateDbContext(string[] args)
    {
        var configuration = new EFSqliteConfiguration(DESIGN_TIME_CONNECTION_STRING);
        var optionsBuilder = new DbContextOptionsBuilder<IamDbContext>();
        configuration.Configure(optionsBuilder);
        return new IamDbContext(configuration);
    }
}
