using QueryBuilderEngine.Core.Execution.Metadata;

namespace QueryBuilderEngine.Core.Sql.Metadata;

public interface ISqlMetadataGetter : IDatabaseGetter, ITableGetter, IColumnGetter;