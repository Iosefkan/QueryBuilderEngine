using System.Data;
using System.Diagnostics;
using MinimalResult;
using MongoDB.Bson;
using MongoDB.Driver;
using QueryBuilderEngine.Core;
using QueryBuilderEngine.Core.Build;
using QueryBuilderEngine.Core.Build.Exceptions;
using QueryBuilderEngine.Core.Execution.HealthCheck;
using QueryBuilderEngine.Core.Execution.Metadata;
using QueryBuilderEngine.Core.IR;
using QueryBuilderEngine.Core.IR.Filters;
using QueryBuilderEngine.Core.Execution.Parametrization;

namespace QueryBuilderEngine.Providers.MongoDb;

public class MongoDbProvider : IQueryExecutionProvider<BsonArray>, IDataSourceHealthCheck, IDatabaseGetter, ITableGetter
{
    private BsonArray _pipeline = null!;
    private string? _databaseName;
    private string? _collectionName;
    private bool _needsDistinct;
    private SelectExpression[] _selects = null!;
    // Build
    public Result<BuiltQuery<BsonArray>> Build(QueryModel queryModel)
    {
        return Result.Try(() =>
        {
            _pipeline = new BsonArray();
            _databaseName = null;
            _collectionName = null;
            _needsDistinct = false;
            
            VisitDistinctExpression(queryModel.Distinct);
            VisitSelectExpression(queryModel.Selects);
            queryModel.From.Map(
                from => VisitFromExpression(from),
                _ => throw new QueryBuildException("Subquery is not supported for this data source."));
            VisitJoinExpression(queryModel.Joins);
            VisitFilterExpression(queryModel.Filter);
            VisitGroupExpression(queryModel.Group);
            VisitSortExpression(queryModel.Sorts);
            VisitLimitExpression(queryModel.Limit);

            if (string.IsNullOrWhiteSpace(_databaseName) || string.IsNullOrWhiteSpace(_collectionName))
            {
                throw new QueryBuildException("From expression must specify [database, collection].");
            }

            var metadata = new MongoDbQueryMetadata(_databaseName!, _collectionName!);
            return new BuiltQuery<BsonArray>(_pipeline, metadata);
        });
    }

    public void VisitSelectExpression(in SelectExpression[] selectExpressions)
    {
        _selects = selectExpressions;
    }

    public void VisitFromExpression(in FromExpression fromExpression)
    {
        if (fromExpression.Values is null || fromExpression.Values.Length < 2)
        {
            throw new QueryBuildException("From expression must specify [database, collection].");
        }

        _databaseName = fromExpression.Values[0];
        _collectionName = fromExpression.Values[1];
    }

    public void VisitFilterExpression(in FilterExpression? filterExpression)
    {
        if (filterExpression is null) return;
        var match = BuildFilter(filterExpression);
        _pipeline.Add(new BsonDocument("$match", match));
    }

    public void VisitSortExpression(in SortExpression[]? sortExpressions)
    {
        var sort = BuildSort(sortExpressions);
        if (sort is not null)
        {
            _pipeline.Add(new BsonDocument("$sort", sort));
        }
    }

    public void VisitGroupExpression(in GroupExpression? groupExpression)
    {
        var hasExplicitGroup = groupExpression is not null;
        if (hasExplicitGroup || _needsDistinct)
        {
            var groupStage = BuildGroup(groupExpression, _selects, _needsDistinct);
            _pipeline.Add(new BsonDocument("$group", groupStage));

            var projectAfterGroup = BuildProjectAfterGroup(groupExpression, _selects, _needsDistinct);
            if (projectAfterGroup is not null)
            {
                _pipeline.Add(new BsonDocument("$project", projectAfterGroup));
            }

            return;
        }
        
        var project = BuildProject(_selects);
        if (project is not null)
        {
            _pipeline.Add(new BsonDocument("$project", project));
        }
    }

    public void VisitJoinExpression(in JoinExpression[]? joinExpression)
    {
        if (joinExpression is null || joinExpression.Length == 0) return;
        foreach (var join in joinExpression)
        {
            if (join.JoinType is JoinType.Right or JoinType.Cross or JoinType.Outer)
            {
                throw new QueryBuildException("Join type not supported by MongoDB provider.");
            }

            var foreign = string.Join('.', join.Target);
            var localField = string.Join('.', join.Left);
            var foreignField = string.Join('.', join.Right);
            var asField = SafeKeyFromPath(foreign);

            var lookup = new BsonDocument
            {
                { "from", foreign },
                { "localField", localField },
                { "foreignField", foreignField },
                { "as", asField }
            };
            _pipeline.Add(new BsonDocument("$lookup", lookup));

            var unwind = new BsonDocument
            {
                { "path", "$" + asField },
                { "preserveNullAndEmptyArrays", join.JoinType is not JoinType.Inner }
            };
            _pipeline.Add(new BsonDocument("$unwind", unwind));
        }
    }

    public void VisitDistinctExpression(in DistinctExpression? distinctExpression)
    {
        _needsDistinct = distinctExpression is { Value: true };
    }

    public void VisitLimitExpression(in LimitExpression? limitExpression)
    {
        if (limitExpression is null) return;
        if (limitExpression.Skip is not null)
        {
            _pipeline.Add(new BsonDocument("$skip", limitExpression.Skip.Value));
        }
        if (limitExpression.Take is not null)
        {
            _pipeline.Add(new BsonDocument("$limit", limitExpression.Take.Value));
        }
    }

    // Execution
    public string? ConnectionString { get; set; }
    public Result<DataTable> ExecuteQuery(
        BuiltQuery<BsonArray> builtQuery, 
        List<QueryParameter>? parameters = null)
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            return Result.Fail<DataTable>(new QueryBuildException("Connection string not set."));
        }
        
        if (builtQuery.QueryMetadata is not MongoDbQueryMetadata mongoMeta)
        {
            return Result.Fail<DataTable>(
                new QueryBuildException("Mongo metadata is required to execute query (database and collection)."));
        }
        
        return Result.Try(() =>
        {
            var client = new MongoClient(ConnectionString);
            var database = client.GetDatabase(mongoMeta.Database);
            var collection = database.GetCollection<BsonDocument>(mongoMeta.Collection);
            var pipeline = ApplyParameters(builtQuery.Query, parameters);
            return ExecuteAggregate(collection, pipeline);
        });
    }

    public Result<DataTable> ExecuteQuery(
        BsonArray query, 
        QueryMetadata? queryMetadata = null, 
        List<QueryParameter>? parameters = null)
    {
        return ExecuteQuery(new BuiltQuery<BsonArray>(query, queryMetadata), parameters);
    }

    public async Task<Result<DataTable>> ExecuteQueryAsync(
        BuiltQuery<BsonArray> builtQuery, 
        List<QueryParameter>? parameters = null, 
        CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            return 
                Result.Fail<DataTable>(new QueryBuildException("Connection string not set."));
        }
        
        if (builtQuery.QueryMetadata is not MongoDbQueryMetadata mongoMeta)
        {
            return Result.Fail<DataTable>(
                    new QueryBuildException("Mongo metadata is required to execute query (database and collection)."));
        }
        
        return await Result.Try(async () =>
        {
            var client = new MongoClient(ConnectionString);
            var database = client.GetDatabase(mongoMeta.Database);
            var collection = database.GetCollection<BsonDocument>(mongoMeta.Collection);
            var pipeline = ApplyParameters(builtQuery.Query, parameters);
            return await ExecuteAggregateAsync(collection, pipeline, token);
        });
    }

    public Task<Result<DataTable>> ExecuteQueryAsync(
        BsonArray query, 
        QueryMetadata? queryMetadata = null, 
        List<QueryParameter>? parameters = null, 
        CancellationToken token = default)
    {
        return ExecuteQueryAsync(new BuiltQuery<BsonArray>(query, queryMetadata), parameters, token);
    }
    
    // Metadata
    public async Task<IEnumerable<DatabaseMetadata>> GetDatabasesAsync(CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            throw new ArgumentException($"{nameof(ConnectionString)} cannot be empty or whitespace.", nameof(ConnectionString));
        }

        var client = new MongoClient(ConnectionString);
        using var cursor = await client.ListDatabasesAsync(cancellationToken: token);
        var docs = await cursor.ToListAsync(token);
        return docs.Select(d => new DatabaseMetadata { Name = d.GetValue("name").AsString });
    }

    public async Task<IEnumerable<TableMetadata>> GetTablesAsync(string dbName, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            throw new ArgumentException($"{nameof(ConnectionString)} cannot be empty or whitespace.", nameof(ConnectionString));
        }

        var client = new MongoClient(ConnectionString);
        var db = client.GetDatabase(dbName);
        using var cursor = await db.ListCollectionsAsync(cancellationToken: token);
        var collections = await cursor.ToListAsync(token);
        return collections.Select(c => new TableMetadata
        {
            Name = c.GetValue("name").AsString,
        });
    }
    
    // HealthCheck
    public async Task<DataSourceState> GetDataSourceState(CancellationToken token = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ConnectionString))
            {
                return DataSourceState.Failed;
            }

            var client = new MongoClient(ConnectionString);
            var db = client.GetDatabase("admin");
            var timestamp = Stopwatch.GetTimestamp();
            var cmd = new BsonDocument("ping", 1);
            await db.RunCommandAsync<BsonDocument>(cmd, cancellationToken: token);
            var delta = Stopwatch.GetElapsedTime(timestamp);

            return delta.TotalSeconds switch
            {
                < 1 => DataSourceState.Healthy,
                < 5 => DataSourceState.Degraded,
                _ => DataSourceState.Failed
            };
        }
        catch
        {
            return DataSourceState.Failed;
        }
    }

    // Helpers
    private static BsonArray ApplyParameters(BsonArray pipeline, List<QueryParameter>? parameters)
    {
        if (parameters is null or { Count: <= 0 })
        {
            return pipeline;
        }

        var paramMap = new Dictionary<string, QueryParameter>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in parameters)
        {
            paramMap['@' + p.Key] = p;
        }

        var cloned = new BsonArray();
        foreach (var stage in pipeline)
        {
            cloned.Add(ReplaceParametersInValue(stage, paramMap));
        }

        return cloned;
    }

    private static BsonValue ReplaceParametersInValue(BsonValue value, IDictionary<string, QueryParameter> paramMap)
    {
        switch (value)
        {
            case BsonString s:
            {
                var raw = s.AsString;
                if (!raw.StartsWith("@") || !paramMap.TryGetValue(raw, out var qp)) 
                    return s;
                var bson = ParameterToBson(qp);
                return bson;
            }
            case BsonRegularExpression regex:
            {
                var pattern = regex.Pattern;
                foreach (var kv in paramMap)
                {
                    var key = kv.Key;
                    if (!key.StartsWith("@")) continue;
                    if (pattern.Contains(key, StringComparison.Ordinal))
                    {
                        var val = ConvertParameterToRegexString(kv.Value);
                        pattern = pattern.Replace(key, val, StringComparison.Ordinal);
                    }
                }
                return new BsonRegularExpression(pattern, regex.Options);
            }
            case BsonDocument doc:
            {
                var newDoc = new BsonDocument();
                foreach (var el in doc)
                {
                    var replaced = ReplaceParametersInValue(el.Value, paramMap);
                    newDoc[el.Name] = replaced;
                }
                return newDoc;
            }
            case BsonArray arr:
            {
                var newArr = new BsonArray();
                foreach (var item in arr)
                {
                    var replaced = ReplaceParametersInValue(item, paramMap);
                    if (replaced is BsonArray inner)
                    {
                        foreach (var innerItem in inner)
                        {
                            newArr.Add(innerItem);
                        }

                        continue;
                    }

                    newArr.Add(replaced);
                }
                return newArr;
            }
            default:
                return value;
        }
    }

    private static BsonValue ParameterToBson(in QueryParameter parameter)
    {
        return parameter.Type switch
        {
            QueryParameterType.String => new BsonString(parameter.Value),
            QueryParameterType.Boolean => new BsonBoolean(bool.Parse(parameter.Value)),
            QueryParameterType.DateTime => new BsonDateTime(DateTime.Parse(parameter.Value)),
            QueryParameterType.Number => ParseNumber(parameter.Value),
            QueryParameterType.StringArray => new BsonArray(parameter.Value.Split(';').Select(v => new BsonString(v))),
            QueryParameterType.NumberArray => new BsonArray(parameter.Value.Split(';').Select(ParseNumber)),
            QueryParameterType.DateTimeArray => new BsonArray(parameter.Value.Split(';').Select(v => new BsonDateTime(DateTime.Parse(v)))),
            _ => throw new NotSupportedException("Parameter Type is not supported.")
        };
    }

    private static string ConvertParameterToRegexString(in QueryParameter parameter)
    {
        return parameter.Type switch
        {
            QueryParameterType.String => EscapeRegex(parameter.Value ?? string.Empty),
            QueryParameterType.Number => EscapeRegex(parameter.Value ?? string.Empty),
            QueryParameterType.Boolean => EscapeRegex(parameter.Value ?? string.Empty),
            QueryParameterType.DateTime => EscapeRegex(parameter.Value ?? string.Empty),
            _ => EscapeRegex(parameter.Value ?? string.Empty),
        };
    }

    private static BsonValue ParseNumber(string raw)
    {
        if (long.TryParse(raw, out var l)) 
            return new BsonInt64(l);
        if (double.TryParse(raw, out var d)) 
            return new BsonDouble(d);
        return new BsonString(raw);
    }
    private static BsonDocument BuildFilter(FilterExpression filter)
    {
        switch (filter)
        {
            case BinaryFilter binary:
                return BuildBinaryFilter(binary);
            case LogicalFilter logical:
                return BuildLogicalFilter(logical);
            case NotFilter not:
                var inner = BuildFilter(not.FilterExpression);
                return new BsonDocument("$nor", new BsonArray { inner });
            default:
                throw new NotSupportedException("Filter expression not supported.");
        }
    }

    private static BsonDocument BuildBinaryFilter(BinaryFilter binary)
    {
        var fieldPath = string.Join('.', binary.Field);
        var values = binary.Values.Select(ParseValue).ToArray();
        BsonValue value = values.Length > 0 ? values[0] : BsonNull.Value;

        return binary.Operator switch
        {
            CompareOperator.Equal => new BsonDocument(fieldPath, value),
            CompareOperator.NotEqual => new BsonDocument(fieldPath, new BsonDocument("$ne", value)),
            CompareOperator.More => new BsonDocument(fieldPath, new BsonDocument("$gt", value)),
            CompareOperator.Less => new BsonDocument(fieldPath, new BsonDocument("$lt", value)),
            CompareOperator.MoreEqual => new BsonDocument(fieldPath, new BsonDocument("$gte", value)),
            CompareOperator.LessEqual => new BsonDocument(fieldPath, new BsonDocument("$lte", value)),
            CompareOperator.Null => new BsonDocument(fieldPath, BsonNull.Value),
            CompareOperator.NotNull => new BsonDocument(fieldPath, new BsonDocument("$ne", BsonNull.Value)),
            CompareOperator.In => new BsonDocument(fieldPath, new BsonDocument("$in", new BsonArray(values))),
            CompareOperator.NotIn => new BsonDocument(fieldPath, new BsonDocument("$nin", new BsonArray(values))),
            CompareOperator.Between => new BsonDocument(fieldPath, new BsonDocument
            {
                {"$gte", values.ElementAtOrDefault(0) ?? BsonNull.Value},
                {"$lte", values.ElementAtOrDefault(1) ?? BsonNull.Value},
            }),
            CompareOperator.NotBetween => new BsonDocument("$or", new BsonArray
            {
                new BsonDocument(fieldPath, new BsonDocument("$lt", values.ElementAtOrDefault(0) ?? BsonNull.Value)),
                new BsonDocument(fieldPath, new BsonDocument("$gt", values.ElementAtOrDefault(1) ?? BsonNull.Value)),
            }),
            CompareOperator.Starts => new BsonDocument(fieldPath, new BsonDocument("$regex", new BsonRegularExpression("^" + EscapeRegex(values[0].AsString)))) ,
            CompareOperator.NotStarts => new BsonDocument(fieldPath, new BsonDocument("$not", new BsonDocument("$regex", new BsonRegularExpression("^" + EscapeRegex(values[0].AsString))))),
            CompareOperator.Ends => new BsonDocument(fieldPath, new BsonDocument("$regex", new BsonRegularExpression(EscapeRegex(values[0].AsString) + "$"))),
            CompareOperator.NotEnds => new BsonDocument(fieldPath, new BsonDocument("$not", new BsonDocument("$regex", new BsonRegularExpression(EscapeRegex(values[0].AsString) + "$")))),
            CompareOperator.Contains => new BsonDocument(fieldPath, new BsonDocument("$regex", new BsonRegularExpression(EscapeRegex(values[0].AsString)))) ,
            CompareOperator.NotContains => new BsonDocument(fieldPath, new BsonDocument("$not", new BsonDocument("$regex", new BsonRegularExpression(EscapeRegex(values[0].AsString))))),
            _ => throw new NotSupportedException("Comparison operator not supported."),
        };
    }

    private static string EscapeRegex(string input)
    {
        var specials = new[] {"\\", ".", "+", "*", "?", "^", "$", "(", ")", "[", "]", "{", "}", "|"};
        foreach (var s in specials)
        {
            input = input.Replace(s, "\\" + s);
        }
        return input;
    }

    private static BsonDocument BuildLogicalFilter(LogicalFilter logical)
    {
        var op = logical.Operator == LogicalOperator.And ? "$and" : "$or";
        var arr = new BsonArray();
        foreach (var f in logical.Filters)
        {
            arr.Add(BuildFilter(f));
        }
        return new BsonDocument(op, arr);
    }

    private static BsonDocument? BuildProject(SelectExpression[] selects)
    {
        if (selects.Length == 0) return null;
        var doc = new BsonDocument();
        foreach (var s in selects)
        {
            var path = string.Join('.', s.Field);
            var alias = string.IsNullOrWhiteSpace(s.Alias) ? FieldAliasFromPath(path) : s.Alias!;
            doc[alias] = "$" + path;
        }
        
        doc["_id"] = 0;
        
        return doc;
    }

    private static BsonDocument BuildGroup(GroupExpression? group, SelectExpression[] selects, bool isDistinct)
    {
        var id = new BsonDocument();
        var groupFieldPaths = new HashSet<string>();
        if (group is not null)
        {
            foreach (var f in group.Fields)
            {
                var path = string.Join('.', f);
                var key = SafeKeyFromPath(path);
                id[key] = "$" + path;
                groupFieldPaths.Add(path);
            }
        }
        else if (isDistinct)
        {
            foreach (var s in selects)
            {
                var path = string.Join('.', s.Field);
                var key = SafeKeyFromPath(path);
                id[key] = "$" + path;
                groupFieldPaths.Add(path);
            }
        }

        var groupDoc = new BsonDocument("_id", id);

        // Include declared aggregates
        if (group?.Aggregates is { Length: > 0 })
        {
            foreach (var aggr in group.Aggregates)
            {
                var name = !string.IsNullOrWhiteSpace(aggr.Alias)
                    ? aggr.Alias!
                    : aggr.Function.ToString().ToLowerInvariant() + "_" + SafeKeyFromPath(string.Join('.', aggr.Field));

                groupDoc[name] = aggr.Function switch
                {
                    AggregateFunction.Sum => new BsonDocument("$sum", "$" + string.Join('.', aggr.Field)),
                    AggregateFunction.Average => new BsonDocument("$avg", "$" + string.Join('.', aggr.Field)),
                    AggregateFunction.Count => new BsonDocument("$sum", 1),
                    AggregateFunction.Max => new BsonDocument("$max", "$" + string.Join('.', aggr.Field)),
                    AggregateFunction.Min => new BsonDocument("$min", "$" + string.Join('.', aggr.Field)),
                    _ => throw new NotSupportedException("Aggregate function not supported."),
                };
            }
        }

        // For selects that are not part of group keys, include $first aggregator to carry them through
        if (group is not null)
        {
            foreach (var s in selects)
            {
                var path = string.Join('.', s.Field);
                if (groupFieldPaths.Contains(path)) continue;
                var alias = string.IsNullOrWhiteSpace(s.Alias) ? SafeKeyFromPath(path) : s.Alias!;
                if (!groupDoc.Contains(alias))
                {
                    groupDoc[alias] = new BsonDocument("$first", "$" + path);
                }
            }
        }

        return groupDoc;
    }

    private static BsonDocument BuildProjectAfterGroup(GroupExpression? group, SelectExpression[] selects, bool isDistinct)
    {
        var doc = new BsonDocument();

        if (group is not null)
        {
            // Project only those group keys that are present in selects, honoring aliases
            var groupFieldPaths = new HashSet<string>(group.Fields.Select(f => string.Join('.', f)));
            foreach (var s in selects)
            {
                var path = string.Join('.', s.Field);
                if (!groupFieldPaths.Contains(path)) continue;
                var alias = string.IsNullOrWhiteSpace(s.Alias) ? SafeKeyFromPath(path) : s.Alias!;
                var key = SafeKeyFromPath(path);
                doc[alias] = "$" + "_id." + key;
            }

            // Always include aggregates (they are explicitly defined via group.Aggregates)
            if (group.Aggregates is { Length: > 0 })
            {
                foreach (var aggr in group.Aggregates)
                {
                    var name = !string.IsNullOrWhiteSpace(aggr.Alias)
                        ? aggr.Alias!
                        : aggr.Function.ToString().ToLowerInvariant() + "_" + SafeKeyFromPath(string.Join('.', aggr.Field));
                    doc[name] = 1;
                }

                // Include selected aliases that refer to aggregate outputs
                foreach (var s in selects)
                {
                    if (string.IsNullOrWhiteSpace(s.Alias)) continue;
                    var alias = s.Alias!;
                    if (!doc.Contains(alias))
                    {
                        // If user selected an alias equal to an aggregate output, keep it
                        // (doc[name] = 1 already covers most cases, this ensures duplicates aren't missed)
                        doc[alias] = 1;
                    }
                }
            }

            // Include non-group selected fields that were carried via $first in $group
            foreach (var s in selects)
            {
                var path = string.Join('.', s.Field);
                if (groupFieldPaths.Contains(path)) continue;
                var alias = string.IsNullOrWhiteSpace(s.Alias) ? SafeKeyFromPath(path) : s.Alias!;
                if (!doc.Contains(alias))
                {
                    doc[alias] = 1;
                }
            }
        }
        else if (isDistinct)
        {
            // Distinct without explicit group: group by selects and then project those selects
            foreach (var s in selects)
            {
                var path = string.Join('.', s.Field);
                var alias = string.IsNullOrWhiteSpace(s.Alias) ? SafeKeyFromPath(path) : s.Alias!;
                var keyInId = SafeKeyFromPath(path);
                doc[alias] = "$" + "_id." + keyInId;
            }
        }

        doc["_id"] = 0;

        return doc;
    }

    private static BsonDocument? BuildSort(SortExpression[]? sorts)
    {
        if (sorts is null || sorts.Length == 0) return null;
        var doc = new BsonDocument();
        foreach (var s in sorts)
        {
            var path = string.Join('.', s.Field);
            doc[path] = s.Descending ? -1 : 1;
        }
        return doc;
    }

    private static string FieldAliasFromPath(string path)
    {
        var parts = path.Split('.');
        return parts[^1];
    }

    private static string SafeKeyFromPath(string path)
    {
        var parts = path.Split('.');
        return parts[^1];
    }

    private static BsonValue ParseValue(string? raw)
    {
        if (raw is null) return BsonNull.Value;
        var s = raw.Trim();
        if (s.Equals("null", StringComparison.OrdinalIgnoreCase)) return BsonNull.Value;
        if (s.Equals("true", StringComparison.OrdinalIgnoreCase)) return BsonBoolean.True;
        if (s.Equals("false", StringComparison.OrdinalIgnoreCase)) return BsonBoolean.False;

        if ((s.StartsWith("\"") && s.EndsWith("\"")) || (s.StartsWith("'") && s.EndsWith("'")))
        {
            return new BsonString(s.Substring(1, s.Length - 2));
        }

        if (long.TryParse(s, out var l)) return new BsonInt64(l);
        if (double.TryParse(s, out var d)) return new BsonDouble(d);
        return new BsonString(s);
    }

    private static DataTable ExecuteAggregate(IMongoCollection<BsonDocument> collection, BsonArray pipeline)
    {
        var stages = pipeline.Select(v => (BsonDocument)v).ToList();
        var cursor = collection.Aggregate<BsonDocument>(stages);
        var list = cursor.ToList();
        return ToDataTable(list);
    }

    private static async Task<DataTable> ExecuteAggregateAsync(IMongoCollection<BsonDocument> collection, BsonArray pipeline, CancellationToken token)
    {
        var stages = pipeline.Select(v => (BsonDocument)v).ToList();
        using var cursor = await collection.AggregateAsync<BsonDocument>(stages, cancellationToken: token);
        var list = await cursor.ToListAsync(token);
        return ToDataTable(list);
    }

    private static DataTable ToDataTable(IEnumerable<BsonDocument> documents)
    {
        var table = new DataTable();
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var doc in documents)
        {
            var flat = new Dictionary<string, object?>();
            Flatten(doc, null, flat);

            foreach (var key in flat.Keys)
            {
                if (columns.Add(key))
                {
                    table.Columns.Add(key);
                }
            }

            var row = table.NewRow();
            foreach (var kv in flat)
            {
                row[kv.Key] = kv.Value ?? DBNull.Value;
            }
            table.Rows.Add(row);
        }

        return table;
    }

    private static void Flatten(BsonValue value, string? prefix, IDictionary<string, object?> output)
    {
        if (value is BsonDocument doc)
        {
            foreach (var el in doc.Elements)
            {
                var key = string.IsNullOrEmpty(prefix) ? el.Name : prefix + "." + el.Name;
                Flatten(el.Value, key, output);
            }
            return;
        }

        if (value is BsonArray arr)
        {
            var key = prefix ?? "array";
            output[key] = arr.ToJson();
            return;
        }

        var finalKey = prefix ?? "value";
        output[finalKey] = value switch
        {
            BsonString s => s.AsString,
            BsonBoolean b => b.AsBoolean,
            BsonInt32 i => i.AsInt32,
            BsonInt64 l => l.AsInt64,
            BsonDouble db => db.AsDouble,
            BsonDecimal128 dec => (decimal)dec,
            BsonNull => null,
            _ => value.ToString()
        };
    }
}