using MySql.Data.MySqlClient;
using QueryBuilderEngine.Core.Sql;
using QueryBuilderEngine.Core.Sql.Attributes;

namespace QueryBuilderEngine.Providers.Sql.MySql;

[SqlLimitSyntax(SqlLimitType.LimitOffset, false)]
public class MySqlProvider : BaseSqlExecutionProvider
{
    protected override MySqlConnection GetConnection()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            throw new ArgumentException($"{nameof(ConnectionString)} cannot be empty or whitespace.", nameof(ConnectionString));
        }
        
        return new MySqlConnection(ConnectionString);
    }

    protected override char EndEscape => '`';
    protected override char StartEscape => '`';

    protected override string DatabaseQuery => "SELECT schema_name as name FROM information_schema.schemata;";

    protected override string TableQuery => """
                                            SELECT table_schema as shema, table_name as name 
                                            FROM information_schema.tables  
                                            WHERE table_schema = @dbName
                                            ORDER BY shema, table_name;
                                            """;

    protected override string ColumnQuery => """
                                             SELECT column_name as name, data_type as type 
                                             FROM information_schema.columns 
                                             WHERE table_schema = @shema 
                                                AND table_name = @tableName 
                                             ORDER BY column_name;
                                             """;
}