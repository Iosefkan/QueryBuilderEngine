using System.Data;
using System.Text;
using MinimalResult;
using QueryBuilderEngine.Core;
using QueryBuilderEngine.Core.Build;
using QueryBuilderEngine.Core.Execution.Metadata;
using QueryBuilderEngine.Core.IR;

namespace QueryBuilderEngine.Providers.MongoDb;

public class MongoDbProvider : IQueryExecutionProvider<string>, IDatabaseGetter, ITableGetter
{
    // Build
    public Result<BuiltQuery<string>> Build(QueryModel queryModel)
    {
        throw new NotImplementedException();
    }

    public void VisitSelectExpression(in StringBuilder builder, SelectExpression[] selectExpressions)
    {
        throw new NotImplementedException();
    }

    public void VisitFromExpression(in StringBuilder builder, FromExpression fromExpression)
    {
        throw new NotImplementedException();
    }

    public void VisitFilterExpression(in StringBuilder builder, FilterExpression? filterExpression)
    {
        throw new NotImplementedException();
    }

    public void VisitSortExpression(in StringBuilder builder, SortExpression[]? sortExpressions)
    {
        throw new NotImplementedException();
    }

    public void VisitGroupExpression(in StringBuilder builder, GroupExpression? groupExpression)
    {
        throw new NotImplementedException();
    }

    public void VisitJoinExpression(in StringBuilder builder, JoinExpression[]? joinExpression)
    {
        throw new NotImplementedException();
    }

    public void VisitDistinctExpression(in StringBuilder builder, DistinctExpression? distinctExpression)
    {
        throw new NotImplementedException();
    }

    public void VisitLimitExpression(in StringBuilder builder, LimitExpression? limitExpression)
    {
        throw new NotImplementedException();
    }

    // Execution
    public string? ConnectionString { get; set; }
    public Result<DataTable> ExecuteQuery(BuiltQuery<string> builtQuery)
    {
        throw new NotImplementedException();
    }

    public Result<DataTable> ExecuteQuery(string query, QueryMetadata? queryMetadata = null)
    {
        throw new NotImplementedException();
    }

    public Task<Result<DataTable>> ExecuteQueryAsync(BuiltQuery<string> builtQuery, CancellationToken token = default)
    {
        throw new NotImplementedException();
    }

    public Task<Result<DataTable>> ExecuteQueryAsync(string query, QueryMetadata? queryMetadata = null, CancellationToken token = default)
    {
        throw new NotImplementedException();
    }
    
    // Metadata
    public Task<IEnumerable<DatabaseMetadata>> GetDatabasesAsync(CancellationToken token = default)
    {
        throw new NotImplementedException();
    }

    public Task<IEnumerable<TableMetadata>> GetTablesAsync(string dbName, CancellationToken token = default)
    {
        throw new NotImplementedException();
    }
}