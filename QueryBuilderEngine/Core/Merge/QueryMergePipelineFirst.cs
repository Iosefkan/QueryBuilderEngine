using System.Data;
using QueryBuilderEngine.Core.IR;
using QueryBuilderEngine.Core.Parser.Exceptions;
using QueryBuilderEngine.Core.Pipeline;

namespace QueryBuilderEngine.Core.Merge;

public sealed partial class QueryMergePipeline
{
    public QueryMergePipeline AddFirstMergeStage(
        Func<DataTable> func1,
        MergeType mergeType,
        Func<DataTable> func2,
        MergeQueryModel? queryModel = null)
    {
        if (_firstMergeStage is not null)
        {
            throw new BrokenStateException("First merge stage already set.");
        }
        
        _firstMergeStage = new FirstMergeStageModel
        {
            Table = func1,
        };
        
        var mergeStage = new MergeStageModel
        {
            Table = func2,
            Type = mergeType,
            QueryModel = queryModel
        };
        
        _firstMergeStage.MergeStage = mergeStage;
        _currentMergeStage = mergeStage;
        return this;
    }
    

    public QueryMergePipeline AddFirstMergeStage<T1, T2>(
        IQueryPipeline<T1> pipeline1, 
        MergeType mergeType, 
        IQueryPipeline<T2> pipeline2, 
        MergeQueryModel? queryModel = null)
    {
        return AddFirstMergeStage(
            PipelineWrapper(pipeline1), 
            mergeType, 
            PipelineWrapper(pipeline2), 
            queryModel);
    }
    
    public QueryMergePipeline AddFirstMergeStage<T>(
        IQueryPipeline<T> pipeline, 
        MergeType mergeType, 
        Func<DataTable> func, 
        MergeQueryModel? queryModel = null)
    {
        return AddFirstMergeStage(
            PipelineWrapper(pipeline), 
            mergeType, 
            func, 
            queryModel);
    }
    
    public QueryMergePipeline AddFirstMergeStage<T>(
        Func<DataTable> func, 
        MergeType mergeType, 
        IQueryPipeline<T> pipeline,
        MergeQueryModel? queryModel = null)
    {
        return AddFirstMergeStage(
            func, 
            mergeType, 
            PipelineWrapper(pipeline), 
            queryModel);
    }
}