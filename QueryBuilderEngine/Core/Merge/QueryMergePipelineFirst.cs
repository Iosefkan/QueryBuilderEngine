using System.Data;
using QueryBuilderEngine.Core.IR;
using QueryBuilderEngine.Core.Parser.Exceptions;
using QueryBuilderEngine.Core.Pipeline;

namespace QueryBuilderEngine.Core.Merge;

public sealed partial class QueryMergePipeline
{
    private QueryMergePipeline AddFirstMergeStage(
        in TableGetterWrapper func1,
        MergeType mergeType,
        in TableGetterWrapper func2,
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
    
    public QueryMergePipeline AddFirstMergeStage(
        Func<DataTable> func1,
        MergeType mergeType,
        Func<DataTable> func2,
        MergeQueryModel? queryModel = null)
    {
        return AddFirstMergeStage(
            (TableGetterWrapper)func1, 
            mergeType, 
            (TableGetterWrapper)func2, 
            queryModel);
    }
    
    public QueryMergePipeline AddFirstMergeStage(
        Func<Task<DataTable>> func1,
        MergeType mergeType,
        Func<Task<DataTable>> func2,
        MergeQueryModel? queryModel = null)
    {
        return AddFirstMergeStage(
            (TableGetterWrapper)func1, 
            mergeType, 
            (TableGetterWrapper)func2, 
            queryModel);
    }
    
    public QueryMergePipeline AddFirstMergeStage(
        Func<DataTable> func1,
        MergeType mergeType,
        Func<Task<DataTable>> func2,
        MergeQueryModel? queryModel = null)
    {
        return AddFirstMergeStage(
            (TableGetterWrapper)func1, 
            mergeType, 
            (TableGetterWrapper)func2, 
            queryModel);
    }
    
    public QueryMergePipeline AddFirstMergeStage(
        Func<Task<DataTable>> func1,
        MergeType mergeType,
        Func<DataTable> func2,
        MergeQueryModel? queryModel = null)
    {
        return AddFirstMergeStage(
            (TableGetterWrapper)func1, 
            mergeType, 
            (TableGetterWrapper)func2, 
            queryModel);
    }

    public QueryMergePipeline AddFirstMergeStage(
        IQueryPipeline pipeline1, 
        MergeType mergeType, 
        IQueryPipeline pipeline2, 
        MergeQueryModel? queryModel = null)
    {
        return AddFirstMergeStage(
            TableGetterWrapper.FromPipeline(pipeline1), 
            mergeType, 
            TableGetterWrapper.FromPipeline(pipeline2), 
            queryModel);
    }
    
    public QueryMergePipeline AddFirstMergeStage(
        IQueryPipeline pipeline, 
        MergeType mergeType, 
        Func<DataTable> func, 
        MergeQueryModel? queryModel = null)
    {
        return AddFirstMergeStage(
            TableGetterWrapper.FromPipeline(pipeline), 
            mergeType, 
            func, 
            queryModel);
    }
    
    public QueryMergePipeline AddFirstMergeStage(
        IQueryPipeline pipeline, 
        MergeType mergeType, 
        Func<Task<DataTable>> func, 
        MergeQueryModel? queryModel = null)
    {
        return AddFirstMergeStage(
            TableGetterWrapper.FromPipeline(pipeline), 
            mergeType, 
            func, 
            queryModel);
    }
    
    public QueryMergePipeline AddFirstMergeStage(
        Func<DataTable> func, 
        MergeType mergeType, 
        IQueryPipeline pipeline,
        MergeQueryModel? queryModel = null)
    {
        return AddFirstMergeStage(
            func, 
            mergeType, 
            TableGetterWrapper.FromPipeline(pipeline), 
            queryModel);
    }
    
    public QueryMergePipeline AddFirstMergeStage(
        Func<Task<DataTable>> func, 
        MergeType mergeType, 
        IQueryPipeline pipeline,
        MergeQueryModel? queryModel = null)
    {
        return AddFirstMergeStage(
            func, 
            mergeType, 
            TableGetterWrapper.FromPipeline(pipeline), 
            queryModel);
    }
}