using Corely.DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Corely.IAM.DataAccess;

internal static class CollationExtensions
{
    public const string SQLITE_CASE_INSENSITIVE_COLLATION = "NOCASE";

    public static PropertyBuilder<TProperty> ComparedIgnoringCase<TProperty>(
        this PropertyBuilder<TProperty> property,
        IDbTypes dbTypes
    ) =>
        dbTypes.ConfiguredForDatabaseType == DatabaseType.Sqlite
            ? property.UseCollation(SQLITE_CASE_INSENSITIVE_COLLATION)
            : property;
}
