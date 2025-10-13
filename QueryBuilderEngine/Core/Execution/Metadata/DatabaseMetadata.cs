namespace QueryBuilderEngine.Core.Execution.Metadata;

public class DatabaseMetadata : DataSourceMetadata
{
    public required string Name { get; set; } = null!;
}