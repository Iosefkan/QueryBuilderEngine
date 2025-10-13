namespace QueryBuilderEngine.Core.Execution.Metadata;

public interface IColumnGetter
{
    Task<IEnumerable<ColumnMetadata>> GetColumnsAsync(string dbName, string tableName, string schema, CancellationToken token = default);
}