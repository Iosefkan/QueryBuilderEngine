namespace QueryBuilderEngine.Core.IR;

public class QueryModel
{
    public required SelectExpression[] Selects { get; set; } = null!;
    public required FromExpression From { get; set; } = null!;
    public required FilterExpression? Filter { get; set; }
    public required SortExpression[]? Sorts { get; set; }
    public required LimitExpression? Limit { get; set; }
    public required DistinctExpression? Distinct { get; set; }
    public required GroupExpression? Group { get; set; }
    public required JoinExpression[]? Joins { get; set; }
}