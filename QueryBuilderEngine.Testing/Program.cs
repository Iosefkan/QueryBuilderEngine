using System.Data;
using System.Globalization;
using MinimalResult;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using QueryBuilderEngine.Core.Build;
using QueryBuilderEngine.Core.Merge;
using QueryBuilderEngine.Core.Parser;
using QueryBuilderEngine.Core.Pipeline;
using QueryBuilderEngine.Core.Sql.Extensions;
using QueryBuilderEngine.Providers.MongoDb;
using QueryBuilderEngine.Providers.Sql.PgSql;

namespace QueryBuilderEngine.Testing;

class Program
{
    static void Main(string[] args)
    {
        var json = File.ReadAllText("..\\..\\..\\..\\QueryBuilderEngine\\Docs\\query_structure.json");
        
        Console.WriteLine(Test(json));
        /*var testResult = Test();
        Console.WriteLine(Test2(testResult));
        Test3(testResult);*/
    }

    static string Test2(Result<double> test)
    {
        return test
          .Map(num => num.ToString(CultureInfo.InvariantCulture),
            () => "No result");
    }

    static void Test3(Result<double> test)
    {
        test.Map(Console.WriteLine,
          () => Console.WriteLine("No result"));
    }

    static Result<double> Test()
    {
        return Result.Try(() =>
        {
            var num = new Random().NextDouble();
            if (num > 0.5)
            {
                return num;
            }

            throw new Exception();
        });
    }

    static void Test4(string query, string mergeQuery)
    {
        var parser = new QueryParser();
        var parseResult = parser.ParseMerge(query);
        var mergeQueryModel = parseResult.Value;
        var mergeResult = query
            .AsQuery<string>()
            .WithProvider<PgSqlProvider>()
            .WithConnectionString("mongodb://localhost:27017")
            .AsMergeQuery()
            .AddMergeStage(MergeType.FullInclude, 
                query
                    .AsQuery<BsonArray>()
                    .WithProvider<MongoDbProvider>()
                    .WithConnectionString("mongodb://localhost:27017"))
            .AddMergeStage(MergeType.FullExclude, () => new DataTable(), mergeQueryModel)
            .Execute();
    }

    static string Test(string query)
    {
        var build = query
          .AsQuery<BsonArray>()
          .WithProvider<MongoDbProvider>()
          .Build();
        
        var build2 = query
            .AsQuery<string>()
            .WithProvider<PgSqlProvider>()
            .Build();
        
        Console.WriteLine(build2.Value);

        /*
        var result1 = query
          .AsQuery<string>()
          .WithProvider<PgSqlProvider>()
          .WithConnectionString("Wow")
          .Execute();
        
        var result2 =  query
          .AsQuery<string>()
          .WithProvider<PgSqlProvider>()
          .WithConnectionString("Wow")
          .ExecuteAsync();

        var result3 = new PgSqlProvider()
          .WithConnectionString("Wow")
          .ExecuteQueryAsync(build);*/
        
        return build.Value.Query.ToJson(new JsonWriterSettings()
        {
            Indent = true,
        });
    }
}