namespace QueryBuilderEngine.Core.Execution.Metadata;

public class TableMetadata : DataSourceMetadata
{
    public string Scheme { get; set; } = string.Empty;
    public string Name { get; set; } = null!;
}