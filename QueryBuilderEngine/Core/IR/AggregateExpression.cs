namespace QueryBuilderEngine.Core.IR;

public enum AggregateFunction
{
    Sum,
    Average,
    Count,
    Max,
    Min
}

public class AggregateExpression : Expression
{
    public AggregateFunction Function { get; set; }
    public string[] Field { get; set; } = null!;
    public string? Alias { get; set; }
}