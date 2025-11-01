using Oracle.ManagedDataAccess.Client;
using QueryBuilderEngine.Core.Sql;
using QueryBuilderEngine.Core.Sql.Attributes;

namespace QueryBuilderEngine.Providers.Sql.Oracle;

[SqlLimitSyntax(SqlLimitType.FetchOffset)]
public class OracleProvider : BaseSqlExecutionProvider
{
    protected override OracleConnection GetConnection()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            throw new ArgumentException($"{nameof(ConnectionString)} cannot be empty or whitespace.", nameof(ConnectionString));
        }
        
        return new OracleConnection(ConnectionString);
    }
    
    protected override string GetParameterName(string parameterName) => $":{parameterName}";

    protected override string DatabaseQuery => "SELECT sys_context('userenv','instance_name') as \"name\" FROM dual";

    protected override string TableQuery => """
                                            SELECT object_name as "name" 
                                            FROM USER_OBJECTS 
                                            WHERE object_type = 'TABLE' OR 
                                            object_type = 'VIEW' 
                                            ORDER BY object_name
                                            """;

    protected override string ColumnQuery => @"SELECT column_name as ""name"", LOWER(data_type) as ""type"" FROM all_tab_columns WHERE table_name=:tableName";
}