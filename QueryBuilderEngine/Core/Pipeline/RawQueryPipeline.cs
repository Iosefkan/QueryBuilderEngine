using System.Data;
using MinimalResult;
using QueryBuilderEngine.Core.Build;
using QueryBuilderEngine.Core.Execution.Parametrization;

namespace QueryBuilderEngine.Core.Pipeline;

public sealed class RawQueryPipeline<T> : IQueryPipeline<T>
{
    private IQueryExecutionProvider<T>? _provider;
    
    public required T Query { get; init; }
    public string? ConnectionString { get; private set; }
    public QueryMetadata? QueryMetadata { get; private set; }
    public List<QueryParameter>? Parameters { get; private set; }
    
    public RawQueryPipeline<T> WithConnectionString(string connectionString)
    {
        ConnectionString = connectionString;
        return this;
    }
    
    public RawQueryPipeline<T> WithParameters(List<QueryParameter> parameters)
    {
        Parameters = parameters;
        return this;
    }
    
    public RawQueryPipeline<T> WithMetadata(QueryMetadata metadata)
    {
        QueryMetadata = metadata;
        return this;
    }
    
    public RawQueryPipeline<T> WithProvider<TP>() where TP : IQueryExecutionProvider<T>, new()
    {
        _provider = new TP();
        return this;
    }
    
    public Result<DataTable> Execute()
    {
        if (ConnectionString is null) 
            return Result.Fail<DataTable>("Connection string not set.");
        if (_provider is null) 
            return Result.Fail<DataTable>("Provider not set.");
        
        _provider.ConnectionString = ConnectionString;

        return _provider.ExecuteQuery(Query, QueryMetadata, Parameters);
    }
    
    public async Task<Result<DataTable>> ExecuteAsync(CancellationToken token = default)
    {
        if (ConnectionString is null) 
            return Result.Fail<DataTable>("Connection string not set.");
        if (_provider is null) 
            return Result.Fail<DataTable>("Provider not set.");
        
        _provider.ConnectionString = ConnectionString;
        
        return await _provider.ExecuteQueryAsync(Query, QueryMetadata, Parameters, token);
    }
}

public static class RawQueryPipelineExtensions
{
    public static RawQueryPipeline<T> AsRawQuery<T>(this T query)
    {
        return new RawQueryPipeline<T> { Query = query };
    }
}