namespace QueryBuilderEngine.Core.IR.Filters;

public class BinaryFilter : FilterExpression
{
    public string[] Field { get; set; } = null!;
    public CompareOperator Operator { get; set; }
    public string[] Values { get; set; } = null!;
}