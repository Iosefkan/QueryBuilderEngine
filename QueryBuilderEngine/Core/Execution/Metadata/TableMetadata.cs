using QueryBuilderEngine.Core.Execution.Metadata;

namespace QueryBuilderEngine.Core.Execution.Metadata;

public class TableMetadata : DataSourceMetadata
{
    public string? Schema { get; set; }
    public string Table { get; set; } = null!;
}