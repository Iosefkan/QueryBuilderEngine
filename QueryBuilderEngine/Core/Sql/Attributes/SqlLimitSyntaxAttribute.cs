namespace QueryBuilderEngine.Core.Sql.Attributes;

public enum SqlLimitType
{
    TopOffset,
    LimitOffset,
    FetchOffset,
}

[AttributeUsage(AttributeTargets.Class)]
public class SqlLimitSyntaxAttribute : Attribute
{
    public SqlLimitType LimitType { get; private set; }
    public bool IsOffsetSeparate { get; private set; }

    public SqlLimitSyntaxAttribute(SqlLimitType limitType, bool isOffsetSeparate = true)
    {
        LimitType = limitType;
        IsOffsetSeparate = isOffsetSeparate;
    }
}