using MinimalUnion;

namespace QueryBuilderEngine.Core.IR;

public class QueryModel
{
    public required SelectExpression[] Selects { get; set; } = null!;
    public required Union<FromExpression, QueryModel> From { get; set; }
    public FilterExpression? Filter { get; set; }
    public SortExpression[]? Sorts { get; set; }
    public LimitExpression? Limit { get; set; }
    public DistinctExpression? Distinct { get; set; }
    public GroupExpression? Group { get; set; }
    public JoinExpression[]? Joins { get; set; }
}