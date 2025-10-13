namespace QueryBuilderEngine.Core.IR;

public enum JoinType
{
    Inner,
    Left,
    Right,
    Cross,
    Outer
}

public static class JoinTypeExtensions
{
    public static string ToSqlJoin(this JoinType joinType)
    {
        return joinType switch
        {
            JoinType.Inner => "INNER",
            JoinType.Left => "LEFT",
            JoinType.Right => "RIGHT",
            JoinType.Cross => "CROSS",
            JoinType.Outer => "FULL OUTER",
        };
    }
}

public class JoinExpression : Expression
{
    public string[] Target { get; set; } = null!;
    public JoinType? JoinType { get; set; }
    public string[] Right { get; set; } = null!;
    public string[] Left { get; set; } = null!;
}