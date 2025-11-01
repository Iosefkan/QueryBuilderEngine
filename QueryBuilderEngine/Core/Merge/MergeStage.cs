using System.Data;
using QueryBuilderEngine.Core.IR;

namespace QueryBuilderEngine.Core.Merge;

internal class FirstMergeStageModel
{
    public required TableGetterWrapper Table { get; init; }
    public MergeStageModel? MergeStage { get; set; }
}

internal class MergeStageModel
{
    public required MergeType Type { get; init; }
    public required TableGetterWrapper Table { get; init; }
    public MergeQueryModel? QueryModel { get; init; }
    public MergeStageModel? NextMergeStage { get; set; }
}