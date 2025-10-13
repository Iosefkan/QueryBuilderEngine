using System.Globalization;
using MinimalResult;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using QueryBuilderEngine.Core.Build;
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
        test
        .Map(Console.WriteLine,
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

    static string Test(string query)
    {
        var build = query
          .AsQuery<BsonArray>()
          .WithProvider<MongoDbProvider>()
          .Build();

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