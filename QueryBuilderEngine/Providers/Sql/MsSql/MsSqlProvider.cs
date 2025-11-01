using Microsoft.Data.SqlClient;
using QueryBuilderEngine.Core.Sql;
using QueryBuilderEngine.Core.Sql.Attributes;

namespace QueryBuilderEngine.Providers.Sql.MsSql;

[SqlLimitSyntax(SqlLimitType.TopOffset)]
public class MsSqlProvider : BaseSqlExecutionProvider
{
    protected override SqlConnection GetConnection()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            throw new ArgumentException($"{nameof(ConnectionString)} cannot be empty or whitespace.", nameof(ConnectionString));
        }
        
        return new SqlConnection(ConnectionString);
    }
    
    protected override char EndEscape => ']';
    protected override char StartEscape => '[';
    
    protected override string DatabaseQuery => "SELECT name FROM sys.databases ORDER BY name ASC";
    
    protected override string TableQuery => """
                                            DECLARE @sql NVARCHAR(MAX);
                                            SET @sql = N'SELECT TABLE_SCHEMA as scheme, TABLE_NAME as name
                                                         FROM ' + QUOTENAME(@dbName) + N'.INFORMATION_SCHEMA.TABLES
                                                         WHERE TABLE_SCHEMA != ''sysdiagrams''
                                                         ORDER BY scheme, name;';
                                            EXEC(@sql);
                                            """;

    protected override string ColumnQuery => """
                                             DECLARE @sql NVARCHAR(MAX);
                                             
                                             SET @sql = N'
                                                 SELECT COLUMN_NAME as name, DATA_TYPE as type
                                                 FROM ' + QUOTENAME(@dbName) + N'.INFORMATION_SCHEMA.COLUMNS
                                                 WHERE TABLE_NAME = @tableName
                                                   AND TABLE_SCHEMA = @scheme
                                                 ORDER BY COLUMN_NAME ASC;';
                                             
                                             EXEC sp_executesql 
                                                 @sql,
                                                 N'@tableName SYSNAME, @scheme SYSNAME',
                                                 @tableName = @tableName,
                                                 @scheme = @scheme;
                                             """;
}