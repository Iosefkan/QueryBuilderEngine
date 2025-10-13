using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Text;
using Dapper;
using MinimalResult;
using QueryBuilderEngine.Core.Build;
using QueryBuilderEngine.Core.Build.Exceptions;
using QueryBuilderEngine.Core.Execution.HealthCheck;
using QueryBuilderEngine.Core.Execution.Metadata;
using QueryBuilderEngine.Core.IR;
using QueryBuilderEngine.Core.IR.Filters;
using QueryBuilderEngine.Core.Sql.Attributes;
using QueryBuilderEngine.Core.Sql.Metadata;

namespace QueryBuilderEngine.Core.Sql;

[SqlLimitSyntax(SqlLimitType.LimitOffset)]
[AllowedJoins(JoinType.Cross, JoinType.Inner, JoinType.Left, JoinType.Right)]
public abstract class BaseSqlExecutionProvider : IQueryExecutionProvider<string>, ISqlMetadataGetter, IDataSourceHealthCheck
{
    private (SqlLimitType, bool) GetSqlLimitSyntax()
    {
        if (GetType().GetCustomAttributes(typeof(SqlLimitSyntaxAttribute), true)
                .FirstOrDefault() is SqlLimitSyntaxAttribute attribute)
        {
            return (attribute.LimitType, attribute.IsOffsetSeparate);
        }

        throw new InvalidOperationException();
    }

    private JoinType[] GetAllowedJoins()
    {
        if (GetType().GetCustomAttributes(typeof(AllowedJoinsAttribute), true)
                .FirstOrDefault() is AllowedJoinsAttribute attribute)
        {
            return attribute.AllowedJoins;
        }

        throw new InvalidOperationException();
    }

    private string EscapedArray(IEnumerable<string> values) =>
        string.Join('.', values.Select(EscapedValue));
    
    private StringBuilder Builder { get; set; } = null!;

    /// Build
    protected virtual string EscapedValue(string value)
    {
        if (value.StartsWith("@"))
        {
            return value;
        }

        return $"{StartEscape}{value}{EndEscape}";
    }

    protected virtual char StartEscape => '"';
    protected virtual char EndEscape => '"';
    protected virtual string GetOperator(CompareOperator op, string[] values)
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
            CompareOperator.In => $"IN ({string.Join(", ", values)})",
            CompareOperator.NotIn => $"NOT IN ({string.Join(", ", values)})",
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
    
    protected virtual string GetAggregate(AggregateFunction function)
    {
        return function switch
        {
            AggregateFunction.Average => "AVG",
            AggregateFunction.Count => "COUNT",
            AggregateFunction.Max => "MAX",
            AggregateFunction.Min => "MIN",
            AggregateFunction.Sum => "SUM",
            _ => throw new NotSupportedException("Aggregate function not supported.")
        };
    }

    public Result<BuiltQuery<string>> Build(QueryModel queryModel)
    {
        return Result.Try(() =>
        {
            var (limitSyntax, _) = GetSqlLimitSyntax();
            Builder = new StringBuilder();
            Builder.Append("SELECT");
            VisitDistinctExpression(Builder, queryModel.Distinct);
            if (limitSyntax is SqlLimitType.TopOffset && queryModel.Limit is { Skip: null, Take: not null })
            {
                Builder.Append($" TOP {queryModel.Limit.Take}");
            }
            VisitSelectExpression(Builder, queryModel.Selects);
            AddGroupAggregates(queryModel.Group?.Aggregates);
            VisitFromExpression(Builder, queryModel.From);
            VisitJoinExpression(Builder, queryModel.Joins);
            VisitFilterExpression(Builder, queryModel.Filter);
            VisitGroupExpression(Builder, queryModel.Group);
            VisitSortExpression(Builder, queryModel.Sorts);
            VisitLimitExpression(Builder, queryModel.Limit);

            return new BuiltQuery<string>(Builder.ToString());
        });
    }

    private void AddGroupAggregates(AggregateExpression[]? aggregates)
    {
        if (aggregates is null) return;
        Builder.Append(", ");
        for (int i = 0; i < aggregates.Length; i++)
        {
            var aggr = aggregates[i];
            var field = $"{GetAggregate(aggr.Function)}({EscapedArray(aggr.Field)})";
            Builder.Append(field);
            if (!string.IsNullOrEmpty(aggr.Alias))
            {
                Builder.Append(" AS " + EscapedValue(aggr.Alias));
            }

            if (i != aggregates.Length - 1)
            {
                Builder.Append(", ");
            }
        }
    }

    public void VisitSelectExpression(in StringBuilder builder, SelectExpression[] selectExpressions)
    {
        builder.Append(" ");
        for (int i = 0; i < selectExpressions.Length; i++)
        {
            var select = selectExpressions[i];
            Builder.Append(EscapedArray(select.Field));
            if (!string.IsNullOrEmpty(select.Alias))
            {
                builder.Append(" AS " + EscapedValue(select.Alias));
            }

            if (i != selectExpressions.Length - 1)
            {
                Builder.Append(", ");
            }
        }
    }

    public void VisitFromExpression(in StringBuilder builder, FromExpression fromExpression)
    {
        builder.Append(" FROM " + EscapedArray(fromExpression.Values));
    }

    public void VisitFilterExpression(in StringBuilder builder, FilterExpression? filterExpression)
    {
        if (filterExpression is null) return;
        builder.Append(" WHERE ");
        builder.Append(AddFilterExpression(filterExpression));
    }

    private string AddFilterExpression(FilterExpression filterExpression)
    {
        switch (filterExpression)
        {
            case BinaryFilter binary:
                return $"{EscapedArray(binary.Field)} {GetOperator(binary.Operator, binary.Values)}";
            case LogicalFilter logical:
            {
                var op = logical.Operator is LogicalOperator.And ? "AND" : "OR";
                var builder = new StringBuilder();
                for (int i = 0; i < logical.Filters.Length; i++)
                {
                    builder.Append('(' + AddFilterExpression(logical.Filters[i]) + ')');
                    if (i != logical.Filters.Length - 1)
                    {
                        builder.Append($" {op} ");
                    }
                }

                return builder.ToString();
            }
            case NotFilter not:
                return $"NOT ({AddFilterExpression(not.FilterExpression)})";
            default:
                throw new NotSupportedException("Filter expression not supported.");
        }
    }

    public void VisitSortExpression(in StringBuilder builder, SortExpression[]? sortExpressions)
    {
        if (sortExpressions is null) return;
        builder.Append(" ORDER BY");
        for (int i = 0; i < sortExpressions.Length; i++)
        {
            var sort = sortExpressions[i];
            var order = sort.Descending ? "DESC" : "ASC";
            builder.Append($" {EscapedArray(sort.Field)} {order}");
            if (i != sortExpressions.Length - 1)
            {
                builder.Append(',');
            }
        }
    }

    public void VisitGroupExpression(in StringBuilder builder, GroupExpression? groupExpression)
    {
        if (groupExpression is null) return;
        builder.Append(" GROUP BY");
        for (int i = 0; i < groupExpression.Fields.Length; i++)
        {
            var group = groupExpression.Fields[i];
            builder.Append($" {EscapedArray(group)}");
            if (i != groupExpression.Fields.Length - 1)
            {
                builder.Append(',');
            }
        }
    }

    public void VisitJoinExpression(in StringBuilder builder, JoinExpression[]? joinExpression)
    {
        if (joinExpression is null) return;
        var allowedJoins = GetAllowedJoins();
        foreach (var join in joinExpression)
        {
            if (join.JoinType is not null && !allowedJoins.Contains(join.JoinType.Value))
            {
                throw new QueryBuildException("Join type not allowed.");
            }

            var joinType = join.JoinType?.ToSqlJoin();
            joinType = joinType is null ? string.Empty : " " + joinType;
            builder.Append($"{joinType} JOIN ");
            builder.Append(EscapedArray(join.Target));
            builder.Append(" ON ");
            builder.Append($"{EscapedArray(join.Left)} = {EscapedArray(join.Right)}");
        }
    }

    public void VisitDistinctExpression(in StringBuilder builder, DistinctExpression? distinctExpression)
    {
        if (distinctExpression is { Value: true })
        {
            builder.Append(" DISTINCT");
        }
    }

    public void VisitLimitExpression(in StringBuilder builder, LimitExpression? limitExpression)
    {
        if (limitExpression is null) return;
        var (limitSyntax, isOffsetSeparate) = GetSqlLimitSyntax();

        if (limitSyntax is SqlLimitType.TopOffset && limitExpression.Skip is null) return;
        if (!isOffsetSeparate && limitExpression is { Skip: not null, Take: null })
        {
            throw new QueryBuildException("Limit is required for offset expression.");
        }

        var skip = limitExpression.Skip;
        var take = limitExpression.Take;
        
        switch (limitSyntax)
        {
            case SqlLimitType.TopOffset:
                if (take is not null && skip is not null)
                {
                    builder.Append($" OFFSET {skip} ROWS FETCH NEXT {take} ROWS ONLY");
                }
                
                break;
            case SqlLimitType.LimitOffset:
                if (take is not null)
                {
                    builder.Append($" LIMIT {take}");
                }
                
                if (skip is not null)
                {
                    builder.Append($" OFFSET {skip}");
                }
                break;
            case SqlLimitType.FetchOffset:
                if (skip is not null)
                {
                    builder.Append($" OFFSET {skip} ROWS");
                }
                
                if (take is not null)
                {
                    builder.Append($" FETCH FIRST {take} ROW ONLY");
                }
                
                break;
            default:
                throw new NotSupportedException("Limit type not supported.");
        }
    }

    /// Execution
    protected abstract DbConnection GetConnection();
    public string? ConnectionString { get; set; }

    public virtual Result<DataTable> ExecuteQuery(BuiltQuery<string> builtQuery)
    {
        return ExecuteQuery(builtQuery.Query);
    }

    public virtual Result<DataTable> ExecuteQuery(string query, QueryMetadata? queryMetadata = null)
    {
        return Result.Try(() =>
        {
            using var connection = GetConnection();
            connection.Open();
            
            using var command = connection.CreateCommand();
            command.CommandText = query;
            command.CommandType = CommandType.Text;
            command.CommandTimeout = 30;

            var reader = command.ExecuteReader();
            DataTable table = new();
            table.Load(reader);
            
            return table;
        });
    }

    public virtual async Task<Result<DataTable>> ExecuteQueryAsync(BuiltQuery<string> builtQuery, CancellationToken token = default)
    {
        return await ExecuteQueryAsync(builtQuery.Query, builtQuery.QueryMetadata, token);
    }

    public virtual async Task<Result<DataTable>> ExecuteQueryAsync(string query, QueryMetadata? queryMetadata = null, CancellationToken token = default)
    {
        return await Result.Try(async () =>
        {
            await using var connection = GetConnection();
            await connection.OpenAsync(token);

            await using var command = connection.CreateCommand();
            command.CommandText = query;
            command.CommandType = CommandType.Text;
            command.CommandTimeout = 30;

            var reader = await command.ExecuteReaderAsync(token);
            DataTable table = new();
            table.Load(reader);

            return table;
        });
    }
    
    // Metadata
    protected abstract string DatabaseQuery { get; }

    public virtual async Task<IEnumerable<DatabaseMetadata>> GetDatabasesAsync(CancellationToken token = default)
    {
        await using var connection = GetConnection();
        var definition = new CommandDefinition(DatabaseQuery, cancellationToken: token);
        return await connection.QueryAsync<DatabaseMetadata>(definition);
    }
    
    protected abstract string TableQuery { get; }

    public virtual async Task<IEnumerable<TableMetadata>> GetTablesAsync(string dbName, CancellationToken token = default)
    {
        await using var connection = GetConnection();
        var definition = new CommandDefinition(
            TableQuery, 
            parameters: new { dbName }, 
            cancellationToken: token);
        
        return await connection.QueryAsync<TableMetadata>(definition);
    }
    protected abstract string ColumnQuery { get; }

    public virtual async Task<IEnumerable<ColumnMetadata>> GetColumnsAsync(string dbName, string tableName, string schema, CancellationToken token = default)
    {
        await using var connection = GetConnection();
        var definition = new CommandDefinition(
            ColumnQuery,
            parameters: new { schema, dbName, tableName }, 
            cancellationToken: token);
        return await connection.QueryAsync<ColumnMetadata>(definition);
    }
    
    // HealthCheck
    protected const double DegradedInSeconds = 5;
    public virtual async Task<DataSourceState> GetDataSourceState(CancellationToken token = default)
    {
        try
        {
            await using var connection = GetConnection();
            var timestamp = Stopwatch.GetTimestamp();
            await connection.OpenAsync(token);
            var delta = Stopwatch.GetElapsedTime(timestamp);

            return (connection.State, delta.TotalSeconds) switch
            {
                (ConnectionState.Open, > DegradedInSeconds) => DataSourceState.Healthy,
                (ConnectionState.Open, < DegradedInSeconds) => DataSourceState.Degraded,
                _ => DataSourceState.Failed,
            };
        }
        catch
        {
            return DataSourceState.Failed;
        }
    }
}