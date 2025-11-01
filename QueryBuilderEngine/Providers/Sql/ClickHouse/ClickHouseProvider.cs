using System.Text;
using System.Text.RegularExpressions;
using ClickHouse.Client.ADO;
using QueryBuilderEngine.Core.Execution.Parametrization;
using QueryBuilderEngine.Core.IR;
using QueryBuilderEngine.Core.Sql;
using QueryBuilderEngine.Core.Sql.Attributes;

namespace QueryBuilderEngine.Providers.Sql.ClickHouse;

[SqlLimitSyntax(SqlLimitType.FetchOffset)]
[AllowedJoins(JoinType.Cross, JoinType.Left, JoinType.Right, JoinType.Inner)]
public class ClickHouseProvider : BaseSqlExecutionProvider
{
    protected override ClickHouseConnection GetConnection()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            throw new ArgumentException($"{nameof(ConnectionString)} cannot be empty or whitespace.", nameof(ConnectionString));
        }
        
        return new ClickHouseConnection(ConnectionString);
    }
    
    protected override string EscapedValue(string value)
    {
        if (value.StartsWith("{"))
        {
            return value;
        }

        return $"{StartEscape}{value}{EndEscape}";
    }
    
    protected override char EndEscape => '`';
    protected override char StartEscape => '`';
    
    protected override string DatabaseQuery => 
        "SELECT name FROM system.databases WHERE name NOT IN ('INFORMATION_SCHEMA', 'system', 'information_schema')";

    protected override string TableQuery => 
        "SELECT name FROM system.tables WHERE database = {dbName : String}";

    protected override string ColumnQuery => 
        "SELECT name, type FROM system.columns WHERE table={tableName : String} AND database={dbName : String}";
    
    protected override string ExpandEnum(
        string query, 
        QueryParameterType type, 
        in QueryParameter parameter, 
        ref List<QueryParameter> parameters)
    {
        var values = parameter.Value.Split(';');
        StringBuilder builder = new();
        Regex paramRegex = new("{\\s*" + parameter.Key + "\\s*:\\sArray\\((.+)\\)\\s*}");
        var matches = paramRegex.Match(query);
        var paramType = matches.Groups[1].Value;
        for (int j = 0; j < values.Length; j++)
        {
            var key = $"{parameter.Key}{j + 1}";
            builder.Append(GetParameterName(key, paramType));
            if (j != values.Length - 1)
            {
                builder.Append(", ");
            }
            parameters.Add(new QueryParameter(key, values[j], type));
        }

        return paramRegex.Replace(query, builder.ToString());
    }

    private string GetParameterName(string key, string type) => $"{{{key}: {type}}}";
}