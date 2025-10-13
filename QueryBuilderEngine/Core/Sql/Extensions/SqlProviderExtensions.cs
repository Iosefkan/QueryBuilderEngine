namespace QueryBuilderEngine.Core.Sql.Extensions;

public static class SqlProviderExtensions
{
    public static BaseSqlExecutionProvider WithConnectionString(this BaseSqlExecutionProvider provider,
        string connectionString)
    {
        provider.ConnectionString = connectionString;
        return provider;
    }
}