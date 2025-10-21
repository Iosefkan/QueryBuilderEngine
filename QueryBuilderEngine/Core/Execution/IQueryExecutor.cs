using System.Data;
using MinimalResult;
using QueryBuilderEngine.Core.Build;
using QueryBuilderEngine.Core.Execution.Parametrization;

namespace QueryBuilderEngine.Core.Execution;

public interface IQueryExecutor<T>
{
    string? ConnectionString { get; set; }
    Result<DataTable> ExecuteQuery(BuiltQuery<T> builtQuery, List<QueryParameter>? parameters = null);
    Result<DataTable> ExecuteQuery(T query, QueryMetadata? queryMetadata = null, List<QueryParameter>? parameters = null);
    Task<Result<DataTable>> ExecuteQueryAsync(BuiltQuery<T> builtQuery, List<QueryParameter>? parameters = null, CancellationToken token = default);
    Task<Result<DataTable>> ExecuteQueryAsync(T query, QueryMetadata? queryMetadata = null, List<QueryParameter>? parameters = null, CancellationToken token = default);
}