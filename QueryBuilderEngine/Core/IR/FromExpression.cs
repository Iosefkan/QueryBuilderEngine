namespace QueryBuilderEngine.Core.IR;

public class FromExpression : Expression
{
    public required string[] Values { get; set; }
}