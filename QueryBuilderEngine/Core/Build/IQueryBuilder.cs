using MinimalResult;
using QueryBuilderEngine.Core.IR;

namespace QueryBuilderEngine.Core.Build;

public interface IQueryBuilder<T> : IExpressionVisitor
{
    Result<BuiltQuery<T>> Build(QueryModel queryModel);
}