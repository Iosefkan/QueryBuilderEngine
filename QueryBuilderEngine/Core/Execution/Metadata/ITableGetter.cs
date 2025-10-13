namespace QueryBuilderEngine.Core.Execution.Metadata;

public interface ITableGetter
{
    Task<IEnumerable<TableMetadata>> GetTablesAsync(string dbName, CancellationToken token = default);
}