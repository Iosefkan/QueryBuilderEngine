using System.Data;
using MinimalResult;
using QueryBuilderEngine.Core.Merge.Exceptions;
using QueryBuilderEngine.Core.Merge.Filterer;
using QueryBuilderEngine.Core.Merge.Merger;
using QueryBuilderEngine.Core.Pipeline;

namespace QueryBuilderEngine.Core.Merge;

public sealed partial class QueryMergePipeline
{
    private readonly IDataTableFilterer _filterer = new DataTableFilterer();
    private readonly IDataTableMerger _merger = new DataTableMerger();
    
    private FirstMergeStageModel? _firstMergeStage;
    private MergeStageModel? _currentMergeStage;

    internal QueryMergePipeline Init(Func<DataTable> func)
    {
        _firstMergeStage = new FirstMergeStageModel
        {
            Table = func
        };
        return this;
    }
    
    internal QueryMergePipeline Init(Func<Task<DataTable>> func)
    {
        _firstMergeStage = new FirstMergeStageModel
        {
            Table = func
        };
        return this;
    }
    
    internal QueryMergePipeline Init(IQueryPipeline pipeline)
    {
        _firstMergeStage = new FirstMergeStageModel
        {
            Table = TableGetterWrapper.FromPipeline(pipeline)
        };
        return this;
    }
    
    public Result<DataTable> Execute()
    {
        if (_firstMergeStage is null || _currentMergeStage is null)
        {
            return new DataTable();
        }

        return Result.Try(() =>
        {
            DataTable current = _firstMergeStage.Table.GetTable();
            var mergeStage = _firstMergeStage.MergeStage;
            while (mergeStage is not null)
            {
                var table = mergeStage.Table.GetTable();
                var mergeType = mergeStage.Type;
                current = _merger.Merge(current, table, mergeType);
                if (mergeStage.QueryModel is not null)
                {
                    current = _filterer.Filter(current, mergeStage.QueryModel);
                }
                
                mergeStage = mergeStage.NextMergeStage;
            }

            return current;
        });
    }
    
    public Task<Result<DataTable>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (_firstMergeStage is null || _currentMergeStage is null)
        {
            return Task.FromResult(Result.Success(new DataTable()));
        }

        return Result.Try(async () =>
        {
            DataTable current = await _firstMergeStage.Table.GetTableAsync(cancellationToken);
            var mergeStage = _firstMergeStage.MergeStage;
            while (mergeStage is not null)
            {
                var table = await mergeStage.Table.GetTableAsync(cancellationToken);
                var mergeType = mergeStage.Type;
                current = _merger.Merge(current, table, mergeType);
                if (mergeStage.QueryModel is not null)
                {
                    current = _filterer.Filter(current, mergeStage.QueryModel);
                }
                
                mergeStage = mergeStage.NextMergeStage;
            }

            return current;
        });
    }
}

public static class QueryPipelineExtensions
{
    public static QueryMergePipeline AsMergeQuery(this IQueryPipeline queryPipeline)
    {
        return new QueryMergePipeline().Init(queryPipeline);
    }

    public static QueryMergePipeline AsMergeQuery(this DataTable dataTable)
    {
        return new QueryMergePipeline().Init(() => dataTable);
    }
    
    public static QueryMergePipeline AsMergeQuery(this Func<DataTable> func)
    {
        return new QueryMergePipeline().Init(func);
    }
    
    public static QueryMergePipeline AsMergeQuery(this Func<Task<DataTable>> func)
    {
        return new QueryMergePipeline().Init(func);
    }
}