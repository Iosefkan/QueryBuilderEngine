using System.Data;
using MinimalResult;
using QueryBuilderEngine.Core.Execution.Parametrization;

namespace QueryBuilderEngine.Core.Pipeline;

public interface IQueryPipeline
{
    string? ConnectionString { get; }
    List<QueryParameter>? Parameters { get; }
    Result<DataTable> Execute();
    Task<Result<DataTable>> ExecuteAsync(CancellationToken token = default);
}