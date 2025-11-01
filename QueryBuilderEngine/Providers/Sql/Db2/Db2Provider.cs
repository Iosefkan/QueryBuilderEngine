using IBM.Data.Db2;
using QueryBuilderEngine.Core.Sql;
using QueryBuilderEngine.Core.Sql.Attributes;

namespace QueryBuilderEngine.Providers.Sql.Db2;

[SqlLimitSyntax(SqlLimitType.FetchOffset)]
public class Db2Provider : BaseSqlExecutionProvider
{
    protected override DB2Connection GetConnection()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            throw new ArgumentException($"{nameof(ConnectionString)} cannot be empty or whitespace.", nameof(ConnectionString));
        }
        
        return new DB2Connection(ConnectionString);
    }
    
    protected override string DatabaseQuery => "SELECT DISTINCT DB_NAME AS \"name\" FROM TABLE (MON_GET_MEMORY_SET ('DATABASE', NULL, -2))";
    
    protected override string TableQuery => """
                                            SELECT TABSCHEMA AS "scheme", TABNAME AS "name" 
                                            FROM SYSCAT.TABLES 
                                            WHERE TABSCHEMA NOT LIKE 'SYS%' 
                                              AND TYPE IN ('T', 'V') 
                                            ORDER BY TABSCHEMA, TABNAME; 
                                            """;

    protected override string ColumnQuery => """
                                             SELECT
                                                 NAME AS "name",
                                                 COLTYPE AS "type"
                                             FROM
                                                 SYSIBM.SYSCOLUMNS
                                             WHERE
                                                 TBNAME = @tableName AND TBCREATOR = @scheme;
                                             """;
}