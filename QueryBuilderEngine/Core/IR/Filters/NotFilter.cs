namespace QueryBuilderEngine.Core.IR.Filters;

public class NotFilter : FilterExpression
{
    public FilterExpression FilterExpression { get; set; } = null!;
}