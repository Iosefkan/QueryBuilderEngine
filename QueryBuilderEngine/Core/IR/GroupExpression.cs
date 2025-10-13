namespace QueryBuilderEngine.Core.IR;

public class GroupExpression : Expression
{
    public string[][] Fields { get; set; } = null!;
    public AggregateExpression[]? Aggregates { get; set; }
}