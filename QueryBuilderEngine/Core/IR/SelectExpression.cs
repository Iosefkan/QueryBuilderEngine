namespace QueryBuilderEngine.Core.IR;

public class SelectExpression : Expression
{
    public string[] Field { get; set; } = null!;
    public string? Alias { get; set; }
}