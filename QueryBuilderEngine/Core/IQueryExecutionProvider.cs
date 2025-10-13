using QueryBuilderEngine.Core.Build;
using QueryBuilderEngine.Core.Execution;

namespace QueryBuilderEngine.Core;

public interface IQueryExecutionProvider<T> : IQueryBuilder<T>, IQueryExecutor<T>;