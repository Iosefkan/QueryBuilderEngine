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
    
    internal QueryMergePipeline Init<T>(IQueryPipeline<T> pipeline)
    {
        _firstMergeStage = new FirstMergeStageModel
        {
            Table = PipelineWrapper(pipeline)
        };
        return this;
    }
    
    private static Func<DataTable> PipelineWrapper<T>(IQueryPipeline<T> pipeline)
    {
        return () =>
        {
            var result = pipeline.Execute();
            if (!result.IsSuccess)
            {
                throw new MergeStageException("Error while getting data for merge.", result.Exception!);
            }

            return result.Value;
        };
    }
    
    public Result<DataTable> Execute()
    {
        if (_firstMergeStage is null || _currentMergeStage is null)
        {
            return new DataTable().ToResult();
        }

        return Result.Try(() =>
        {
            DataTable current = _firstMergeStage.Table();
            var mergeStage = _firstMergeStage.MergeStage;
            while (mergeStage is not null)
            {
                var table = mergeStage.Table();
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
    public static QueryMergePipeline AsMergeQuery<T>(this IQueryPipeline<T> queryPipeline)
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
}