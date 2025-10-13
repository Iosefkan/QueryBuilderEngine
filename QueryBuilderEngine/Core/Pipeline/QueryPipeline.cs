using System.Data;
using MinimalResult;
using QueryBuilderEngine.Core.Build;
using QueryBuilderEngine.Core.IR;
using QueryBuilderEngine.Core.Parser;

namespace QueryBuilderEngine.Core.Pipeline;

public class QueryPipeline<T>
{
    private IQueryParser _queryParser = new QueryParser();
    private IQueryExecutionProvider<T>? _provider;
    
    public required string Query { get; init; }
    public string? ConnectionString { get; private set; }

    public QueryPipeline<T> WithQueryParser(IQueryParser queryParser)
    {
        _queryParser = queryParser;
        return this;
    }
    
    public QueryPipeline<T> WithProvider<TP>() where TP : IQueryExecutionProvider<T>, new()
    {
        _provider = new TP();
        return this;
    }
    
    public QueryPipeline<T> WithConnectionString(string connectionString)
    {
        ConnectionString = connectionString;
        return this;
    }
    
    public Result<BuiltQuery<T>> Build()
    {
        if (_provider is null) 
            return Result.Fail<BuiltQuery<T>>("Provider not set.");
        var model = _queryParser.Parse(Query);
        if (!model.IsSuccess)
        {
            return Result.Fail<BuiltQuery<T>>(model.Exception!);
        }
        
        return _provider.Build(model.Value);
    }
    
    public Result<DataTable> Execute()
    {
        if (ConnectionString is null) 
            return Result.Fail<DataTable>("Connection string not set.");
        if (_provider is null) 
            return Result.Fail<DataTable>("Provider not set.");
        
        _provider.ConnectionString = ConnectionString;
        var model = _queryParser.Parse(Query);
        if (!model.IsSuccess)
            return Result.Fail<DataTable>(model.Exception!);
        var build = _provider.Build(model.Value);
        if (!build.IsSuccess)
            return Result.Fail<DataTable>(build.Exception!);
        
        return _provider.ExecuteQuery(build.Value);
    }
    
    public async Task<Result<DataTable>> ExecuteAsync(CancellationToken token = default)
    {
        if (ConnectionString is null) 
            return Result.Fail<DataTable>("Connection string not set.");
        if (_provider is null) 
            return Result.Fail<DataTable>("Provider not set.");
        
        _provider.ConnectionString = ConnectionString;
        var model = _queryParser.Parse(Query);
        if (!model.IsSuccess)
            return Result.Fail<DataTable>(model.Exception!);
        var build = _provider.Build(model.Value);
        if (!build.IsSuccess)
            return Result.Fail<DataTable>(build.Exception!);
        
        return await _provider.ExecuteQueryAsync(build.Value, token);
    }
}


public static class QueryPipelineExtensions
{
    public static QueryPipeline<T> AsQuery<T>(this string query)
    {
        return new QueryPipeline<T> { Query = query };
    }
}