namespace QueryBuilderEngine.Core.IR;

public class MergeQueryModel
{
    public required SelectExpression[] Selects { get; set; } = null!;
    public FilterExpression? Filter { get; set; }
    public SortExpression[]? Sorts { get; set; }
    public LimitExpression? Limit { get; set; }
    public DistinctExpression? Distinct { get; set; }
    public GroupExpression? Group { get; set; }
}