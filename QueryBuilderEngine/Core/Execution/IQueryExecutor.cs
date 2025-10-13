using System.Data;
using MinimalResult;
using QueryBuilderEngine.Core.Build;

namespace QueryBuilderEngine.Core.Execution;

public interface IQueryExecutor<T>
{
    string? ConnectionString { get; set; }
    Result<DataTable> ExecuteQuery(BuiltQuery<T> builtQuery);
    Result<DataTable> ExecuteQuery(T query, QueryMetadata? queryMetadata = null);
    Task<Result<DataTable>> ExecuteQueryAsync(BuiltQuery<T> builtQuery, CancellationToken token = default);
    Task<Result<DataTable>> ExecuteQueryAsync(T query, QueryMetadata? queryMetadata = null, CancellationToken token = default);
}