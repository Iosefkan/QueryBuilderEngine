using System.Data;
using System.Globalization;
using System.Text;
using MinimalResult;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using QueryBuilderEngine.Core.Build;
using QueryBuilderEngine.Core.Execution.Parametrization;
using QueryBuilderEngine.Core.Merge;
using QueryBuilderEngine.Core.Parser;
using QueryBuilderEngine.Core.Pipeline;
using QueryBuilderEngine.Core.Sql.Extensions;
using QueryBuilderEngine.Providers.MongoDb;
using QueryBuilderEngine.Providers.Sql.MySql;
using QueryBuilderEngine.Providers.Sql.PgSql;

namespace QueryBuilderEngine.Testing;

class Program
{
    static void Main(string[] args)
    {
        /*var json = File.ReadAllText("..\\..\\..\\..\\QueryBuilderEngine\\Docs\\query_structure.json");
        
        Console.WriteLine(Test(json));*/

        var result = TestMerging();
        if (result.IsSuccess)
        {
            PrintTable(result.Value);
        }
        else
        {
            Console.WriteLine(result.Exception);
        }
    }

    static string Test(string query)
    {
        var build = query
            .AsQuery<string>()
            .WithProvider<PgSqlProvider>()
            .Build();

        if (build.IsSuccess)
        {
            return build.Value.Query;
        }
        return string.Empty;
    }


    static Result<DataTable> TestMerging()
    {
        const string pgSqlConnectionString = "Host=localhost;Port=5444;Username=user;Password=password;Database=database";
        const string mySqlConnectionString = "Server=localhost;Port=3306;User ID=user;Password=password;Database=database";
        const string mongodbConnectionString = "mongodb://user:password@localhost:27017";
        var query = File.ReadAllText("D:\\Projects\\QueryBuilderEngine\\QueryBuilderEngine.Testing\\TestData\\pgSql.json");
        var mySqlQuery =
            File.ReadAllText("D:\\Projects\\QueryBuilderEngine\\QueryBuilderEngine.Testing\\TestData\\mySql.json");
        var pgRawQuery = File.ReadAllText("D:\\Projects\\QueryBuilderEngine\\QueryBuilderEngine.Testing\\TestData\\rawPgSqlQuery.sql");
        var mongodbQuery =
            File.ReadAllText("D:\\Projects\\QueryBuilderEngine\\QueryBuilderEngine.Testing\\TestData\\mongodb.json");
        
        
        return query
            .AsQuery<string>()
            .WithProvider<PgSqlProvider>()
            .WithConnectionString(pgSqlConnectionString)
            .WithParameters([new QueryParameter("param", "30;27;35;29;24", QueryParameterType.NumberArray)])
            .AsMergeQuery()
            .AddMergeStage(MergeType.FullInclude, 
                mySqlQuery
                    .AsQuery<string>()
                    .WithProvider<MySqlProvider>()
                    .WithConnectionString(mySqlConnectionString))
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
            .Execute();
    }


    static void PrintTable(DataTable table)
    {
        if (table.Columns.Count == 0)
        {
            Console.WriteLine("<DataTable has no columns>");
            return;
        }

        // Compute column widths (consider headers and all row values)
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
            if (text == null)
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
            Type type = Nullable.GetUnderlyingType(value.GetType()) ?? value.GetType();
            switch (Type.GetTypeCode(type))
            {
                case TypeCode.Byte:
                case TypeCode.SByte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.UInt64:
                case TypeCode.Single:
                case TypeCode.Double:
                case TypeCode.Decimal:
                    return true;
                default:
                    return false;
            }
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

        // Header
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

        // Rows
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
            // Still show a bottom border even for empty datasets
            Console.WriteLine(bottomBorder);
            Console.WriteLine("(0 rows)");
            return;
        }

        Console.WriteLine(bottomBorder);
    }
}