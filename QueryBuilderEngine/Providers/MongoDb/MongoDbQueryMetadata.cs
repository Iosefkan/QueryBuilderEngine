using QueryBuilderEngine.Core.Build;

namespace QueryBuilderEngine.Providers.MongoDb;

public class MongoDbQueryMetadata : QueryMetadata
{
    public MongoDbQueryMetadata(string database, string collection)
    {
        Database = database;
        Collection = collection;
    }

    protected override string DataSourceName => "MongoDB";

    public string Database { get; }
    public string Collection { get; }
}