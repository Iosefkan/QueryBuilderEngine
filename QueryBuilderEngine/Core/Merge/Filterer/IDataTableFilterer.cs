using System.Data;
using QueryBuilderEngine.Core.IR;

namespace QueryBuilderEngine.Core.Merge.Filterer;

public interface IDataTableFilterer
{
    DataTable Filter(DataTable dataTable, MergeQueryModel mergeQuery);
}