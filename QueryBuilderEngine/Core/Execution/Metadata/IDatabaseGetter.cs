namespace QueryBuilderEngine.Core.Execution.Metadata;

public interface IDatabaseGetter
{
    Task<IEnumerable<DatabaseMetadata>> GetDatabasesAsync(CancellationToken token = default);
}