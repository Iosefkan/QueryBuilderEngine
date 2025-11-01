using System.Data;
using MinimalUnion;
using QueryBuilderEngine.Core.Merge.Exceptions;
using QueryBuilderEngine.Core.Pipeline;

namespace QueryBuilderEngine.Core.Merge;

internal readonly struct TableGetterWrapper
{
    // This class have a separate handling for IQueryPipeline because C# does not permit
    // implicit or explicit conversion to and from an interface
    private readonly Union<Func<DataTable>, Func<Task<DataTable>>> _getter;
    private readonly IQueryPipeline? _queryPipeline;

    private TableGetterWrapper(Union<Func<DataTable>, Func<Task<DataTable>>> getter)
    {
        _getter = getter;
    }

    private TableGetterWrapper(IQueryPipeline queryPipeline)
    {
        _queryPipeline = queryPipeline ?? throw new ArgumentNullException(nameof(queryPipeline));
    }


    public static TableGetterWrapper FromPipeline(IQueryPipeline getter)
    {
        return new(getter);
    }
    
    public static implicit operator TableGetterWrapper(Func<DataTable> getter)
    {
        return new(getter);
    }
    
    public static implicit operator TableGetterWrapper(Func<Task<DataTable>> getter)
    {
        return new(getter);
    }
    
    public DataTable GetTable()
    {
        if (_queryPipeline is not null)
        {
            var res = _queryPipeline.Execute();
            if (!res.IsSuccess)
            {
                throw new MergeStageException("Error while getting data for merge.", res.Exception!);
            }

            return res.Value;
        }
        
        return _getter.Map(
            func => func(),
            asyncFunc => asyncFunc().GetAwaiter().GetResult());
    }

    public async Task<DataTable> GetTableAsync(CancellationToken cancellationToken = default)
    {
        if (_queryPipeline is not null)
        {
            var res = await _queryPipeline.ExecuteAsync(cancellationToken);
            if (!res.IsSuccess)
            {
                throw new MergeStageException("Error while getting data for merge.", res.Exception!);
            }

            return res.Value;
        }
        
        return await _getter.Map(
            func => Task.FromResult(func()),
            asyncFunc => asyncFunc());
    }
}