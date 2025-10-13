namespace QueryBuilderEngine.Core.IR;

public class SortExpression : Expression
{
    public string[] Field { get; set; } = null!;
    public bool Descending { get; set; }
}