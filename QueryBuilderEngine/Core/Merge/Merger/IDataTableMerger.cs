using System.Data;

namespace QueryBuilderEngine.Core.Merge.Merger;

public interface IDataTableMerger
{
    DataTable Merge(DataTable dataTable1, DataTable dataTable2, MergeType mergeType);
    
    DataTable MergeRightInclude(DataTable dataTable1, DataTable dataTable2);
    DataTable MergeLeftInclude(DataTable dataTable1, DataTable dataTable2);
    DataTable MergeFullInclude(DataTable dataTable1, DataTable dataTable2);
    
    DataTable MergeRightExclude(DataTable dataTable1, DataTable dataTable2);
    DataTable MergeLeftExclude(DataTable dataTable1, DataTable dataTable2);
    DataTable MergeFullExclude(DataTable dataTable1, DataTable dataTable2);
}