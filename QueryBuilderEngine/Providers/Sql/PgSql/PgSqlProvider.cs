using Npgsql;
using QueryBuilderEngine.Core.IR.Filters;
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
                                            SELECT table_schema as shema, table_name as name 
                                            FROM information_schema.tables  
                                            where table_catalog=@dbName and 
                                            (table_schema not like 'pg_%' and table_schema != 'information_schema') 
                                            ORDER BY shema, table_name;
                                            """;

    protected override string ColumnQuery => """
                                             SELECT column_name AS name, data_type AS type 
                                             FROM information_schema.columns 
                                             WHERE table_schema=@schema
                                               AND table_catalog=@dbName
                                               AND table_name=@tableName 
                                             ORDER BY column_name;
                                             """;
    
    
    protected override string GetOperator(CompareOperator op, string[] values)
    {
        return op switch
        {
            CompareOperator.Equal => $"= {values[0]}",
            CompareOperator.NotEqual => $"!= {values[0]}",
            CompareOperator.More => $"> {values[0]}",
            CompareOperator.Less => $"< {values[0]}",
            CompareOperator.MoreEqual => $">= {values[0]}",
            CompareOperator.LessEqual => $"<= {values[0]}",
            CompareOperator.Null => "IS NULL",
            CompareOperator.NotNull => "IS NOT NULL",
            CompareOperator.In => $"= ANY(ARRAY[{string.Join(", ", values)}])",
            CompareOperator.NotIn => $"= NOT ANY(ARRAY[{string.Join(", ", values)}])",
            CompareOperator.Between => $"BETWEEN {values[0]} AND {values[1]}",
            CompareOperator.NotBetween => $"NOT BETWEEN {values[0]} AND {values[1]}",
            CompareOperator.Starts => $"LIKE ('{values[0]}%')",
            CompareOperator.NotStarts => $"NOT LIKE ('{values[0]}%')",
            CompareOperator.Ends => $"LIKE ('%{values[0]}')",
            CompareOperator.NotEnds => $"NOT LIKE ('%{values[0]}')",
            CompareOperator.Contains => $"LIKE ('%{values[0]}%')",
            CompareOperator.NotContains => $"NOT LIKE ('%{values[0]}%')",
            _ => throw new NotSupportedException("Comparison operator not supported.")
        };
    }
}