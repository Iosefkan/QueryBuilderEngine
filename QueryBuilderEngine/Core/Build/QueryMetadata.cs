namespace QueryBuilderEngine.Core.Build;

public abstract class QueryMetadata
{
    protected abstract string DataSourceName { get; }

    public override string ToString()
    {
        return DataSourceName + " query metadata";
    }
}