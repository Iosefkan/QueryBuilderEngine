using Npgsql;
using QueryBuilderEngine.Core.Sql;
using QueryBuilderEngine.Core.Sql.Attributes;

namespace QueryBuilderEngine.Providers.Sql.PgSql;

[SqlLimitSyntax(SqlLimitType.LimitOffset)]
public class PgSqlProvider : BaseSqlExecutionProvider
{
    protected override NpgsqlConnection GetConnection()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            throw new ArgumentException($"{nameof(ConnectionString)} cannot be empty or whitespace.", nameof(ConnectionString));
        }
        
        return new NpgsqlConnection(ConnectionString);
    }

    protected override string DatabaseQuery => "SELECT current_database() as name;";

    protected override string TableQuery => """
                                            SELECT table_schema as scheme, table_name as name 
                                            FROM information_schema.tables  
                                            where table_catalog=@dbName and 
                                            (table_schema not like 'pg_%' and table_schema != 'information_schema') 
                                            ORDER BY scheme, table_name;
                                            """;

    protected override string ColumnQuery => """
                                             SELECT column_name AS name, data_type AS type 
                                             FROM information_schema.columns 
                                             WHERE table_schema=@scheme
                                               AND table_catalog=@dbName
                                               AND table_name=@tableName 
                                             ORDER BY column_name;
                                             """;
}