namespace QueryBuilderEngine.Core.Execution.Metadata;

public class ColumnMetadata : DataSourceMetadata
{
    public required string Name { get; set; } = null!;
    public required string Type { get; set; } = null!;
}