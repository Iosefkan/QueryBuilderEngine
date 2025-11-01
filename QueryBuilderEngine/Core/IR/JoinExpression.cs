namespace QueryBuilderEngine.Core.IR;

public enum JoinType
{
    Inner,
    Left,
    Right,
    Cross,
    Outer
}

public class JoinExpression : Expression
{
    public string[] Target { get; set; } = null!;
    public JoinType? JoinType { get; set; }
    public string[] Right { get; set; } = null!;
    public string[] Left { get; set; } = null!;
}