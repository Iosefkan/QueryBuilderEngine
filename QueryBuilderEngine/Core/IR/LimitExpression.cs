namespace QueryBuilderEngine.Core.IR;

public class LimitExpression : Expression
{
    public int? Skip { get; set; }
    public int? Take { get; set; }
}