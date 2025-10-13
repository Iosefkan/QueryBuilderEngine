using System.Text;
using QueryBuilderEngine.Core.IR;

namespace QueryBuilderEngine.Core.Build;

public interface IExpressionVisitor
{
    void VisitSelectExpression(in SelectExpression[] selectExpressions);
    void VisitFromExpression(in FromExpression fromExpression);
    void VisitFilterExpression(in FilterExpression? filterExpression);
    void VisitSortExpression(in SortExpression[]? sortExpressions);
    void VisitGroupExpression(in GroupExpression? groupExpression);
    void VisitJoinExpression(in JoinExpression[]? joinExpression);
    void VisitDistinctExpression(in DistinctExpression? distinctExpression);
    void VisitLimitExpression(in LimitExpression? limitExpression);
}