using System.Data;
using QueryBuilderEngine.Core.IR;
using QueryBuilderEngine.Core.Parser.Exceptions;
using QueryBuilderEngine.Core.Pipeline;

namespace QueryBuilderEngine.Core.Merge;

public partial class QueryMergePipeline
{
    public QueryMergePipeline AddMergeStage(
        MergeType mergeType,
        Func<DataTable> func,
        MergeQueryModel? queryModel = null)
    {
        if (_firstMergeStage is null)
        {
            throw new BrokenStateException("First merge stage not set.");
        }

        var mergeStage = new MergeStageModel
        {
            Table = func,
            Type = mergeType,
            QueryModel = queryModel
        };
        
        if (_currentMergeStage is null)
        {
            _firstMergeStage.MergeStage = mergeStage;
            _currentMergeStage = mergeStage;
        }
        else
        {
            _currentMergeStage.NextMergeStage = mergeStage;
            _currentMergeStage = mergeStage;
        }

        return this;
    }
    
    
    public QueryMergePipeline AddMergeStage<T>(
        MergeType mergeType,
        QueryPipeline<T> pipeline,
        MergeQueryModel? queryModel = null)
    {
        return AddMergeStage(
            mergeType,
            PipelineWrapper(pipeline), 
            queryModel);
    }
}