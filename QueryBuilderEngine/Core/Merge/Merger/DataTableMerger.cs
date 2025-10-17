using System.Data;

namespace QueryBuilderEngine.Core.Merge.Merger;

public class DataTableMerger : IDataTableMerger
{
    public DataTable Merge(DataTable dataTable1, DataTable dataTable2, MergeType mergeType)
    {
        return mergeType switch
        {
            MergeType.RightInclude => MergeRightInclude(dataTable1, dataTable2),
            MergeType.LeftInclude => MergeLeftInclude(dataTable1, dataTable2),
            MergeType.FullInclude => MergeFullInclude(dataTable1, dataTable2),
            MergeType.RightExclude => MergeRightExclude(dataTable1, dataTable2),
            MergeType.LeftExclude => MergeLeftExclude(dataTable1, dataTable2),
            MergeType.FullExclude => MergeFullExclude(dataTable1, dataTable2),
            _ => throw new NotImplementedException(),
        };
    }

    public DataTable MergeRightInclude(DataTable dataTable1, DataTable dataTable2)
    {
        return IncludeToFirst(dataTable2, dataTable1);
    }

    public DataTable MergeLeftInclude(DataTable dataTable1, DataTable dataTable2)
    {
        return IncludeToFirst(dataTable1, dataTable2);
    }

    public DataTable MergeFullInclude(DataTable dataTable1, DataTable dataTable2)
    {
        throw new NotImplementedException();
    }

    public DataTable MergeRightExclude(DataTable dataTable1, DataTable dataTable2)
    {
        return ExcludeFromFirst(dataTable2, dataTable1);
    }

    public DataTable MergeLeftExclude(DataTable dataTable1, DataTable dataTable2)
    {
        return ExcludeFromFirst(dataTable1, dataTable2);
    }

    public DataTable MergeFullExclude(DataTable dataTable1, DataTable dataTable2)
    {
        throw new NotImplementedException();
    }

    private DataTable IncludeToFirst(DataTable dataTable1, DataTable dataTable2)
    {
        throw new NotImplementedException();
    }

    private DataTable ExcludeFromFirst(DataTable dataTable1, DataTable dataTable2)
    {
        throw new NotImplementedException();
    }
}