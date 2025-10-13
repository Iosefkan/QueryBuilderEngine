namespace QueryBuilderEngine.Core.IR.Filters;

public class LogicalFilter : FilterExpression
{
    public LogicalOperator Operator { get; set; }
    public FilterExpression[] Filters { get; set; } = null!;
}