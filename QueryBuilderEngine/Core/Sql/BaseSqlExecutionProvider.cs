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
using QueryBuilderEngine.Core.Execution.Parametrization;
using QueryBuilderEngine.Core.Sql.Attributes;
using QueryBuilderEngine.Core.Sql.Metadata;

namespace QueryBuilderEngine.Core.Sql;

[SqlLimitSyntax(SqlLimitType.LimitOffset)]
[AllowedJoins(JoinType.Cross, JoinType.Inner, JoinType.Left, JoinType.Right, JoinType.Outer)]
[ShouldExpandArrayParameters(true)]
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

    private bool ShouldExpandArrayParameters()
    {
        if (GetType().GetCustomAttributes(typeof(ShouldExpandArrayParametersAttribute), true)
                .FirstOrDefault() is ShouldExpandArrayParametersAttribute attribute)
        {
            return attribute.ShouldExpand;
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
    protected virtual string GetParameterName(string name) => $"@{name}";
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
            VisitDistinctExpression(queryModel.Distinct);
            if (limitSyntax is SqlLimitType.TopOffset && queryModel.Limit is { Skip: null, Take: not null })
            {
                Builder.Append($" TOP {queryModel.Limit.Take}");
            }

            if (queryModel.Selects.Length + (queryModel.Group?.Aggregates?.Length ?? 0) == 0)
            {
                Builder.Append(" *");
            }
            else
            {
                VisitSelectExpression(queryModel.Selects);
                if (queryModel is { Selects.Length: > 0, Group.Aggregates.Length: > 0})
                {
                    Builder.Append(", ");
                }
                AddGroupAggregates(queryModel.Group?.Aggregates);
            }
            
            queryModel.From.Map(
                from => VisitFromExpression(from),
                model => HandleSubquery(model));
            
            VisitJoinExpression(queryModel.Joins);
            VisitFilterExpression(queryModel.Filter);
            VisitGroupExpression(queryModel.Group);
            VisitSortExpression(queryModel.Sorts);
            VisitLimitExpression(queryModel.Limit);

            return new BuiltQuery<string>(Builder.ToString());
        });
    }

    protected virtual void HandleSubquery(in QueryModel model)
    {
        var globalBuilder = Builder;
        var res = Build(model);
        if (!res.IsSuccess)
        {
            throw res.Exception!;
        }
        Builder = globalBuilder;
        Builder.Append(" FROM (" + res.Value + ") AS \"virtual_table\"");
    }

    protected virtual void AddGroupAggregates(in AggregateExpression[]? aggregates)
    {
        if (aggregates is null) return;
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

    public void VisitSelectExpression(in SelectExpression[] selectExpressions)
    {
        Builder.Append(" ");
        for (int i = 0; i < selectExpressions.Length; i++)
        {
            var select = selectExpressions[i];
            Builder.Append(EscapedArray(select.Field));
            if (!string.IsNullOrEmpty(select.Alias))
            {
                Builder.Append(" AS " + EscapedValue(select.Alias));
            }

            if (i != selectExpressions.Length - 1)
            {
                Builder.Append(", ");
            }
        }
    }

    public void VisitFromExpression(in FromExpression fromExpression)
    {
        Builder.Append(" FROM " + EscapedArray(fromExpression.Values));
    }

    public void VisitFilterExpression(in FilterExpression? filterExpression)
    {
        if (filterExpression is null) return;
        Builder.Append(" WHERE ");
        Builder.Append(AddFilterExpression(filterExpression));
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

    public void VisitSortExpression(in SortExpression[]? sortExpressions)
    {
        if (sortExpressions is null) return;
        Builder.Append(" ORDER BY");
        for (int i = 0; i < sortExpressions.Length; i++)
        {
            var sort = sortExpressions[i];
            var order = sort.Descending ? "DESC" : "ASC";
            Builder.Append($" {EscapedArray(sort.Field)} {order}");
            if (i != sortExpressions.Length - 1)
            {
                Builder.Append(',');
            }
        }
    }

    public void VisitGroupExpression(in GroupExpression? groupExpression)
    {
        if (groupExpression is null) return;
        Builder.Append(" GROUP BY");
        for (int i = 0; i < groupExpression.Fields.Length; i++)
        {
            var group = groupExpression.Fields[i];
            Builder.Append($" {EscapedArray(group)}");
            if (i != groupExpression.Fields.Length - 1)
            {
                Builder.Append(',');
            }
        }
    }
    
    protected virtual string GetSqlString(JoinType? joinType)
    {
        if (joinType is null) return string.Empty;
        
        return joinType switch
        {
            JoinType.Inner => " INNER",
            JoinType.Left => " LEFT OUTER",
            JoinType.Right => " RIGHT OUTER",
            JoinType.Cross => " CROSS",
            JoinType.Outer => " FULL OUTER",
            _ => throw new NotSupportedException("JoinType not supported.")
        };
    }

    public void VisitJoinExpression(in JoinExpression[]? joinExpression)
    {
        if (joinExpression is null) return;
        var allowedJoins = GetAllowedJoins();
        foreach (var join in joinExpression)
        {
            if (join.JoinType is not null && !allowedJoins.Contains(join.JoinType.Value))
            {
                throw new QueryBuildException("Join type not allowed.");
            }

            var joinType = GetSqlString(join.JoinType);
            Builder.Append($"{joinType} JOIN ");
            Builder.Append(EscapedArray(join.Target));
            if (join.JoinType is JoinType.Cross)
            {
                continue;
            }
            
            Builder.Append(" ON ");
            Builder.Append($"{EscapedArray(join.Left)} = {EscapedArray(join.Right)}");
        }
    }

    public void VisitDistinctExpression(in DistinctExpression? distinctExpression)
    {
        if (distinctExpression is { Value: true })
        {
            Builder.Append(" DISTINCT");
        }
    }

    public void VisitLimitExpression(in LimitExpression? limitExpression)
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
                    Builder.Append($" OFFSET {skip} ROWS FETCH NEXT {take} ROWS ONLY");
                }
                
                break;
            case SqlLimitType.LimitOffset:
                if (take is not null)
                {
                    Builder.Append($" LIMIT {take}");
                }
                
                if (skip is not null)
                {
                    Builder.Append($" OFFSET {skip}");
                }
                break;
            case SqlLimitType.FetchOffset:
                if (skip is not null)
                {
                    Builder.Append($" OFFSET {skip} ROWS");
                }
                
                if (take is not null)
                {
                    Builder.Append($" FETCH FIRST {take} ROW ONLY");
                }
                
                break;
            default:
                throw new NotSupportedException("Limit type not supported.");
        }
    }

    /// Execution
    protected abstract DbConnection GetConnection();
    public string? ConnectionString { get; set; }

    public virtual Result<DataTable> ExecuteQuery(
        BuiltQuery<string> builtQuery, 
        List<QueryParameter>? parameters = null)
    {
        return ExecuteQuery(builtQuery.Query, parameters: parameters);
    }

    public virtual Result<DataTable> ExecuteQuery(
        string query, 
        QueryMetadata? queryMetadata = null, 
        List<QueryParameter>? parameters = null)
    {
        return Result.Try(() =>
        {
            if (ShouldExpandArrayParameters() && parameters is not null)
            {
                (query, parameters) = GetExpandedString(query, parameters);
            }
            
            using var connection = GetConnection();
            var definition = new CommandDefinition(
                query, 
                GetParameterObject(parameters),
                commandTimeout: 30); 
            
            var reader = connection.ExecuteReader(definition);
            DataTable table = new();
            table.Load(reader);

            return table;
        });
    }

    public virtual Task<Result<DataTable>> ExecuteQueryAsync(
        BuiltQuery<string> builtQuery, 
        List<QueryParameter>? parameters = null, 
        CancellationToken token = default)
    {
        return ExecuteQueryAsync(builtQuery.Query, builtQuery.QueryMetadata, parameters, token);
    }

    public virtual async Task<Result<DataTable>> ExecuteQueryAsync(
        string query, 
        QueryMetadata? queryMetadata = null, 
        List<QueryParameter>? parameters = null,
        CancellationToken token = default)
    {
        return await Result.Try(async () =>
        {
            if (ShouldExpandArrayParameters() && parameters is not null)
            {
                (query, parameters) = GetExpandedString(query, parameters);
            }
            
            await using var connection = GetConnection();
            var definition = new CommandDefinition(
                query, 
                parameters: GetParameterObject(parameters), 
                cancellationToken: token,
                commandTimeout: 30); 
            
            var reader = await connection.ExecuteReaderAsync(definition);
            DataTable table = new();
            table.Load(reader);

            return table;
        });
    }

    private DynamicParameters? GetParameterObject(List<QueryParameter>? parameters)
    {
        if (parameters is null) return null;
        var obj = new DynamicParameters();

        foreach (var parameter in parameters)
        {
            obj.Add(parameter.Key, GetParameterValue(parameter));
        }
        
        return obj;
    }
    
    
    private object GetParameterValue(in QueryParameter parameter)
    {
        if (ShouldExpandArrayParameters())
        {
            return parameter.Type switch
            {
                QueryParameterType.String => parameter.Value,
                QueryParameterType.Boolean => bool.Parse(parameter.Value),
                QueryParameterType.DateTime => DateTime.Parse(parameter.Value),
                QueryParameterType.Number => int.Parse(parameter.Value),
                _ => throw new NotSupportedException("Parameter Type is not supported."),
            };
        }
        
        return parameter.Type switch
        {
            QueryParameterType.String => parameter.Value,
            QueryParameterType.Boolean => bool.Parse(parameter.Value),
            QueryParameterType.DateTime => DateTime.Parse(parameter.Value),
            QueryParameterType.Number => int.Parse(parameter.Value),
            QueryParameterType.StringArray => parameter.Value.Split(';').ToList(),
            QueryParameterType.NumberArray => parameter.Value.Split(';').Select(double.Parse).ToList(),
            QueryParameterType.DateTimeArray => parameter.Value.Split(';').Select(DateTime.Parse).ToList(),
            _ => throw new NotSupportedException("Parameter Type is not supported."),
        };
    }
    


    private (string, List<QueryParameter>) GetExpandedString(string query, List<QueryParameter> parameters)
    {
        for (int i = 0; i < parameters.Count;)
        {
            var parameter = parameters[i];
            
            if (parameter.Type is QueryParameterType.StringArray)
            {
                query = ExpandEnum(query, QueryParameterType.String, parameter, ref parameters);
                parameters.RemoveAt(i);
                continue;
            }

            if (parameter.Type is QueryParameterType.NumberArray)
            {
                query = ExpandEnum(query, QueryParameterType.Number, parameter, ref parameters);
                parameters.RemoveAt(i);
                continue;
            }

            if (parameter.Type is QueryParameterType.DateTimeArray)
            {
                query = ExpandEnum(query, QueryParameterType.DateTime, parameter, ref parameters);
                parameters.RemoveAt(i);
                continue;
            }

            i++;
        }
        
        return (query, parameters);
    }

    protected virtual string ExpandEnum(
        string query, 
        QueryParameterType type, 
        in QueryParameter parameter, 
        ref List<QueryParameter> parameters)
    {
        var values = parameter.Value.Split(';');
        StringBuilder builder = new();
        for (int j = 0; j < values.Length; j++)
        {
            var key = $"{parameter.Key}{j + 1}";
            builder.Append(GetParameterName(key));
            if (j != values.Length - 1)
            {
                builder.Append(", ");
            }
            parameters.Add(new QueryParameter(key, values[j], type));
        }

        return query.Replace(GetParameterName(parameter.Key), builder.ToString());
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

    public virtual async Task<IEnumerable<ColumnMetadata>> GetColumnsAsync(string dbName, string tableName, string scheme, CancellationToken token = default)
    {
        await using var connection = GetConnection();
        var definition = new CommandDefinition(
            ColumnQuery,
            parameters: new { scheme, dbName, tableName }, 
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