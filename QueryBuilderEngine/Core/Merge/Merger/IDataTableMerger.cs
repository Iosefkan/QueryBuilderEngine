using System.Data;

namespace QueryBuilderEngine.Core.Merge.Merger;

public interface IDataTableMerger
{
    DataTable Merge(DataTable dataTable1, DataTable dataTable2, MergeType mergeType);
}