using System.Data;
using MinimalResult;
using MinimalUnion;
using QueryBuilderEngine.Core.Build;
using QueryBuilderEngine.Core.Execution.Parametrization;
using QueryBuilderEngine.Core.IR;
using QueryBuilderEngine.Core.Parser;

namespace QueryBuilderEngine.Core.Pipeline;

public sealed class QueryPipeline<T> : IQueryPipeline
{
    private readonly IQueryParser _queryParser = new QueryParser();
    private IQueryExecutionProvider<T>? _provider;
    
    public required Union<string, QueryModel>  Query { get; init; }
    public string? ConnectionString { get; private set; }
    public List<QueryParameter>? Parameters { get; private set; }
    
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
    
    public QueryPipeline<T> WithParameters(List<QueryParameter> parameters)
    {
        Parameters = parameters;
        return this;
    }
    
    public Result<BuiltQuery<T>> Build()
    {
        if (_provider is null) 
            return Result.Fail<BuiltQuery<T>>("Provider not set.");
        
        var model = Query.Map(
            str => _queryParser.Parse(str),
            queryModel => queryModel);
        
        return !model.IsSuccess 
            ? model.ForwardException<BuiltQuery<T>>() 
            : _provider.Build(model.Value);
    }
    
    public Result<DataTable> Execute()
    {
        if (ConnectionString is null) 
            return Result.Fail<DataTable>("Connection string not set.");
        if (_provider is null) 
            return Result.Fail<DataTable>("Provider not set.");
        
        _provider.ConnectionString = ConnectionString;
        
        var model = Query.Map(
            str => _queryParser.Parse(str),
            queryModel => queryModel);
        
        if (!model.IsSuccess)
            return model.ForwardException<DataTable>();
        
        var build = _provider.Build(model.Value);
        return !build.IsSuccess 
            ? build.ForwardException<DataTable>() 
            : _provider.ExecuteQuery(build.Value, Parameters);
    }
    
    public async Task<Result<DataTable>> ExecuteAsync(CancellationToken token = default)
    {
        if (ConnectionString is null) 
            return Result.Fail<DataTable>("Connection string not set.");
        if (_provider is null) 
            return Result.Fail<DataTable>("Provider not set.");
        
        _provider.ConnectionString = ConnectionString;
        
        var model = Query.Map(
            str => _queryParser.Parse(str),
            queryModel => queryModel);
        
        if (!model.IsSuccess)
            return model.ForwardException<DataTable>();
        
        var build = _provider.Build(model.Value);
        if (!build.IsSuccess)
            return build.ForwardException<DataTable>();
        
        return await _provider.ExecuteQueryAsync(build.Value, Parameters, token);
    }
}


public static class QueryPipelineExtensions
{
    public static QueryPipeline<T> AsQuery<T>(this string query)
    {
        return new QueryPipeline<T> { Query = query };
    }
    
    public static QueryPipeline<T> AsQuery<T>(this QueryModel query)
    {
        return new QueryPipeline<T> { Query = query };
    }
}