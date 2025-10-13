namespace QueryBuilderEngine.Core.Execution.HealthCheck;

public interface IDataSourceHealthCheck
{
    Task<DataSourceState> GetDataSourceState(CancellationToken token = default);
}