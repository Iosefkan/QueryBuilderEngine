using System.Text;
using QueryBuilderEngine.Core.IR;

namespace QueryBuilderEngine.Core.Build;

public interface IExpressionVisitor
{
    void VisitSelectExpression(in StringBuilder builder, SelectExpression[] selectExpressions);
    void VisitFromExpression(in StringBuilder builder, FromExpression fromExpression);
    void VisitFilterExpression(in StringBuilder builder, FilterExpression? filterExpression);
    void VisitSortExpression(in StringBuilder builder, SortExpression[]? sortExpressions);
    void VisitGroupExpression(in StringBuilder builder, GroupExpression? groupExpression);
    void VisitJoinExpression(in StringBuilder builder, JoinExpression[]? joinExpression);
    void VisitDistinctExpression(in StringBuilder builder, DistinctExpression? distinctExpression);
    void VisitLimitExpression(in StringBuilder builder, LimitExpression? limitExpression);
}