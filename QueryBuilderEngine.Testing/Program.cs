using System.Data;
using System.Globalization;
using System.Text;
using MinimalResult;
using MongoDB.Bson;
using Oracle.ManagedDataAccess.Client;
using QueryBuilderEngine.Core.Execution.Parametrization;
using QueryBuilderEngine.Core.IR;
using QueryBuilderEngine.Core.IR.Filters;
using QueryBuilderEngine.Core.Merge;
using QueryBuilderEngine.Core.Parser;
using QueryBuilderEngine.Core.Pipeline;
using QueryBuilderEngine.Providers.MongoDb;
using QueryBuilderEngine.Providers.Sql.ClickHouse;
using QueryBuilderEngine.Providers.Sql.Db2;
using QueryBuilderEngine.Providers.Sql.MsSql;
using QueryBuilderEngine.Providers.Sql.MySql;
using QueryBuilderEngine.Providers.Sql.Oracle;
using QueryBuilderEngine.Providers.Sql.PgSql;

namespace QueryBuilderEngine.Testing;

class Program
{
    private const string pgSqlConnectionString = "Host=localhost;Port=5444;Username=user;Password=password;Database=database";
    private const string mySqlConnectionString = "Server=localhost;Port=3306;User ID=user;Password=password;Database=database";
    private const string mongodbConnectionString = "mongodb://user:password@localhost:27017";
    private const string clickhouseConnectionString = "Host=localhost;Port=8123;Username=user;Password=password;Database=testdb";
    private const string mssqlConnectionString = "Server=localhost,1433;User ID=sa;Password=StrongP@ssword;Database=master;TrustServerCertificate=yes;";
    private const string oracleConnectionString = "Data Source=localhost:1521/XEPDB1;User Id=username;Password=password;";
    private const string db2ConnectionString = "Server=localhost:50000;Database=database;UserID=db2inst1;Password=password;";
    
    private static string pgSqlQuery = 
        File.ReadAllText("D:\\Projects\\QueryBuilderEngine\\QueryBuilderEngine.Testing\\TestData\\pgSql1.json");
    private static string mySqlQuery =
        File.ReadAllText("D:\\Projects\\QueryBuilderEngine\\QueryBuilderEngine.Testing\\TestData\\mySql.json");
    private static string pgRawQuery = 
        File.ReadAllText("D:\\Projects\\QueryBuilderEngine\\QueryBuilderEngine.Testing\\TestData\\rawPgSqlQuery.sql");
    private static string mongodbQuery =
        File.ReadAllText("D:\\Projects\\QueryBuilderEngine\\QueryBuilderEngine.Testing\\TestData\\mongodb.json");
    private static string clickhouseQuery = 
        File.ReadAllText("D:\\Projects\\QueryBuilderEngine\\QueryBuilderEngine.Testing\\TestData\\clickhouse.json");
    private static string mssqlQuery =
        File.ReadAllText("D:\\Projects\\QueryBuilderEngine\\QueryBuilderEngine.Testing\\TestData\\mssql.json");
    private static string oracleQuery =
        File.ReadAllText("D:\\Projects\\QueryBuilderEngine\\QueryBuilderEngine.Testing\\TestData\\oracle.json");
    private static string db2Query =
        File.ReadAllText("D:\\Projects\\QueryBuilderEngine\\QueryBuilderEngine.Testing\\TestData\\db2.json");
    
    static async Task Main(string[] args)
    {
        /*var result = await db2Query
            .AsQuery<string>()
            .WithProvider<Db2Provider>()
            .WithConnectionString(db2ConnectionString)
            .WithParameters([new QueryParameter("age", "32;41", QueryParameterType.NumberArray)])
            .ExecuteAsync();*/
        
        /*var result = await pgSqlQuery
            .AsQuery<string>()
            .WithProvider<PgSqlProvider>()
            .WithConnectionString(pgSqlConnectionString)
            .WithParameters([new QueryParameter("param", "30;27;35;29;24", QueryParameterType.NumberArray)])
            .ExecuteAsync();*/
        
        /*var result = await clickhouseQuery
            .AsQuery<string>()
            .WithProvider<ClickHouseProvider>()
            .WithConnectionString(clickhouseConnectionString)
            .WithParameters([new QueryParameter("number", "12;13", QueryParameterType.NumberArray)])
            .ExecuteAsync();
        
        if (result.IsSuccess)
        {
            PrintTable(result.Value);
        }
        else
        {
            Console.WriteLine(result.Exception);
        }*/

        var query = """
                    {
                      "select": [{"field": ["email"]}],
                      "filter": {
                        "field": ["email"],
                        "op": "not null"
                      }
                    }
                    """;
        var result = new QueryParser().ParseMerge(query);
        
        //Console.WriteLine(Test(json));

        var res = await TestMerging();
        if (res.IsSuccess)
        {
            PrintTable(res.Value);
        }
        else
        {
            Console.WriteLine(res.Exception);
        }

        /*var provider = new Db2Provider()
        {
            ConnectionString = db2ConnectionString,
        };*/
        /*var res = provider.ExecuteQuery("");
        if (!res.IsSuccess)
        {
            Console.WriteLine(res.Exception!);
        }
        else
        {
            PrintTable(res.Value);
        }*/
        
        /*using (var conn = new OracleConnection(oracleConnectionString))
        {
            conn.Open();
            Console.WriteLine("Connected to Oracle.");

            // 2. SQL script (simplified for demo)
            string sqlScript = @"
                INSERT INTO USERS (USERNAME, EMAIL, PASSWORD_HASH, LOCATION_ID)
                VALUES ('john', 'wow@myapp.com', 'ho_hash', 1);
            ";

            // 3. Split and execute each command (OracleCommand doesn’t support multiple statements at once)
            foreach (string commandText in sqlScript.Split(';'))
            {
                string trimmed = commandText.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;

                using (var cmd = new OracleCommand(trimmed, conn))
                {
                    try
                    {
                        cmd.ExecuteNonQuery();
                        Console.WriteLine($"Executed: {trimmed.Substring(0, Math.Min(60, trimmed.Length))}...");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error executing statement: {ex.Message}");
                    }
                }
            }

            Console.WriteLine("All commands executed.");
        }*/

        /*var res = await provider.GetDatabasesAsync();
        foreach (var db in res)
        {
            Console.WriteLine("Database: " + db.Name);

            var tables = await provider.GetTablesAsync(db.Name);
            foreach (var table in tables)
            {
                Console.WriteLine($"Table: {table.Scheme}.{table.Name}");

                var columns = await provider.GetColumnsAsync(db.Name, table.Name, table.Scheme);
                foreach (var column in columns)
                {
                    Console.WriteLine($"Column: {column.Name} {column.Type}");
                }
                Console.WriteLine();
            }
            Console.WriteLine();
        }*/
    }

    static string Test(string query)
    {
        var build = query
            .AsQuery<string>()
            .WithProvider<Db2Provider>()
            .Build();

        if (build.IsSuccess)
        {
            return build.Value.Query;
        }
        return string.Empty;
    }


    static Task<Result<DataTable>> TestMerging()
    {
        return pgSqlQuery
            .AsQuery<string>()
            .WithProvider<PgSqlProvider>()
            .WithConnectionString(pgSqlConnectionString)
            .WithParameters([new QueryParameter("param", "30;27;35;29;24", QueryParameterType.NumberArray)])
            .AsMergeQuery()
            .AddMergeStage(MergeType.FullInclude, 
                mySqlQuery
                    .AsQuery<string>()
                    .WithProvider<MySqlProvider>()
                    .WithConnectionString(mySqlConnectionString)
                    .WithParameters([new QueryParameter("age", "31;33", QueryParameterType.NumberArray)]))
            .AddMergeStage(MergeType.FullInclude, 
                pgRawQuery.AsRawQuery()
                    .WithProvider<PgSqlProvider>()
                    .WithConnectionString(pgSqlConnectionString)
                    .WithParameters([new QueryParameter("param", "22;27;29", QueryParameterType.NumberArray)]))
            .AddMergeStage(MergeType.FullInclude,
                mongodbQuery
                    .AsQuery<BsonArray>()
                    .WithProvider<MongoDbProvider>()
                    .WithConnectionString(mongodbConnectionString)
                    .WithParameters([new QueryParameter("age", "23;34;27;29", QueryParameterType.NumberArray)]))
            .AddMergeStage(MergeType.FullInclude,
                clickhouseQuery
                    .AsQuery<string>()
                    .WithProvider<ClickHouseProvider>()
                    .WithConnectionString(clickhouseConnectionString)
                    .WithParameters([new QueryParameter("number", "12;13", QueryParameterType.NumberArray)]))
            .AddMergeStage(MergeType.FullInclude,
                mssqlQuery
                    .AsQuery<string>()
                    .WithProvider<MsSqlProvider>()
                    .WithConnectionString(mssqlConnectionString)
                    .WithParameters([new QueryParameter("nameParam", "Alice;Mary", QueryParameterType.StringArray)]))
            .AddMergeStage(MergeType.FullInclude,
                oracleQuery
                    .AsQuery<string>()
                    .WithProvider<OracleProvider>()
                    .WithConnectionString(oracleConnectionString)
                    .WithParameters([new QueryParameter("dateParam", "2025-10-27 10:03:20;2025-10-27 10:09:36", QueryParameterType.DateTimeArray)]))
            .AddMergeStage(MergeType.FullInclude,
                db2Query
                    .AsQuery<string>()
                    .WithProvider<Db2Provider>()
                    .WithConnectionString(db2ConnectionString)
                    .WithParameters([new QueryParameter("age", "32;41", QueryParameterType.NumberArray)]))
            .ExecuteAsync();
    }


    static void PrintTable(DataTable table)
    {
        if (table.Columns.Count == 0)
        {
            Console.WriteLine("<DataTable has no columns>");
            return;
        }
        
        var columnWidths = new int[table.Columns.Count];
        for (int columnIndex = 0; columnIndex < table.Columns.Count; columnIndex++)
        {
            columnWidths[columnIndex] = table.Columns[columnIndex].ColumnName.Length;
        }

        foreach (DataRow row in table.Rows)
        {
            for (int columnIndex = 0; columnIndex < table.Columns.Count; columnIndex++)
            {
                string cellText = FormatValue(row[columnIndex]);
                if (cellText.Length > columnWidths[columnIndex])
                {
                    columnWidths[columnIndex] = cellText.Length;
                }
            }
        }

        string BuildSeparator(char left, char middle, char right, char fill)
        {
            var separatorBuilder = new StringBuilder();
            separatorBuilder.Append(left);
            for (int columnIndex = 0; columnIndex < table.Columns.Count; columnIndex++)
            {
                separatorBuilder.Append(new string(fill, columnWidths[columnIndex] + 2)); // +2 for padding spaces
                separatorBuilder.Append(columnIndex == table.Columns.Count - 1 ? right : middle);
            }
            return separatorBuilder.ToString();
        }

        string FormatCell(string text, int width, bool rightAlign)
        {
            if (text is null)
            {
                text = string.Empty;
            }
            return rightAlign
                ? " " + text.PadLeft(width) + " "
                : " " + text.PadRight(width) + " ";
        }

        bool IsNumeric(object? value)
        {
            if (value == null || value is DBNull)
            {
                return false;
            }

            if (double.TryParse(value.ToString(), out _))
            {
                return true;
            }

            return false;
        }

        string FormatValue(object? value)
        {
            if (value == null || value is DBNull)
            {
                return "NULL";
            }

            if (value is DateTime dateTime)
            {
                return dateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            }

            if (value is IFormattable formattable && IsNumeric(value))
            {
                return formattable.ToString(null, CultureInfo.InvariantCulture);
            }

            return value.ToString() ?? string.Empty;
        }

        var topBorder = BuildSeparator('+', '+', '+', '-');
        var midBorder = BuildSeparator('+', '+', '+', '-');
        var bottomBorder = BuildSeparator('+', '+', '+', '-');
        
        var headerBuilder = new StringBuilder();
        headerBuilder.Append('|');
        for (int columnIndex = 0; columnIndex < table.Columns.Count; columnIndex++)
        {
            string headerText = table.Columns[columnIndex].ColumnName;
            headerBuilder.Append(FormatCell(headerText, columnWidths[columnIndex], rightAlign: false));
            headerBuilder.Append('|');
        }

        Console.WriteLine(topBorder);
        Console.WriteLine(headerBuilder.ToString());
        Console.WriteLine(midBorder);
        
        foreach (DataRow row in table.Rows)
        {
            var rowBuilder = new StringBuilder();
            rowBuilder.Append('|');
            for (int columnIndex = 0; columnIndex < table.Columns.Count; columnIndex++)
            {
                object? value = row[columnIndex];
                string cellText = FormatValue(value);
                bool rightAlign = IsNumeric(value);
                rowBuilder.Append(FormatCell(cellText, columnWidths[columnIndex], rightAlign));
                rowBuilder.Append('|');
            }
            Console.WriteLine(rowBuilder.ToString());
        }

        if (table.Rows.Count == 0)
        {
            Console.WriteLine(bottomBorder);
            Console.WriteLine("(0 rows)");
            return;
        }

        Console.WriteLine(bottomBorder);
    }
}