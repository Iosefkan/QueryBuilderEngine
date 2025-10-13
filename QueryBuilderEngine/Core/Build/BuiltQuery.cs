namespace QueryBuilderEngine.Core.Build;

public record BuiltQuery<T>(T Query, QueryMetadata? QueryMetadata = null)
{
    public override string ToString()
    {
        return Query?.ToString() ?? string.Empty;
    }
}