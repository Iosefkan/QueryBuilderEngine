using System.Text.Json.Nodes;
using MinimalResult;
using MinimalUnion;
using QueryBuilderEngine.Core.IR;
using QueryBuilderEngine.Core.IR.Filters;
using QueryBuilderEngine.Core.Parser.Exceptions;

namespace QueryBuilderEngine.Core.Parser;

public sealed class QueryParser : IQueryParser
{
    public Result<MergeQueryModel> ParseMerge(string json)
    {
        JsonNode root;
        try
        {
            root = JsonNode.Parse(json)!;
        }
        catch (Exception e)
        {
            return Result.Fail<MergeQueryModel>(e);
        }
        
        return Result.Try(() =>
        {
            var model = new MergeQueryModel
            {
                Selects = ParseSelects(root),
                Limit = ParseLimit(root),
                Sorts = ParseSorts(root),
                Filter = ParseFilter(root[DslFields.Filter]),
                Distinct = ParseDistinct(root),
                Group = ParseGroup(root)
            };

            return model;
        });
    }
    public Result<QueryModel> Parse(string json)
    {
        JsonNode root;
        try
        {
            root = JsonNode.Parse(json)!;
        }
        catch (Exception e)
        {
            return Result.Fail<QueryModel>(e);
        }

        return Result.Try(() => Parse(root));
    }

    private static QueryModel Parse(JsonNode root)
    {
        var model = new QueryModel
        {
            From = ParseFrom(root),
            Selects = ParseSelects(root),
            Limit = ParseLimit(root),
            Sorts = ParseSorts(root),
            Filter = ParseFilter(root[DslFields.Filter]),
            Group = ParseGroup(root),
            Joins = ParseJoins(root),
            Distinct = ParseDistinct(root),
        };

        return model;
    }

    private static DistinctExpression? ParseDistinct(JsonNode root)
    {
        var distinct = root[DslFields.Distinct];
        if (distinct is null) return null;
        
        var value = distinct.GetValue<bool>();
        return new DistinctExpression { Value = value };
    }
    private static LimitExpression? ParseLimit(JsonNode root)
    {
        var limit = root[DslFields.Limit];
        if (limit is null) return null;
        
        var take = limit[DslFields.Take]?.GetValue<int?>();
        if (take < 0) throw new QueryParseException("Take value cannot be negative.");
        
        var skip = limit[DslFields.Skip]?.GetValue<int?>();
        if (skip < 0) throw new QueryParseException("Skip value cannot be negative.");

        return new LimitExpression
        {
            Skip = skip,
            Take = take
        };
    }

    private static JoinExpression[]? ParseJoins(JsonNode root)
    {
        var joins = root[DslFields.Joins]?.AsArray();
        if (joins is null) return null;
        
        var joinList = new List<JoinExpression>();
        foreach (var join in joins)
        {
            var target = join![DslFields.Target]?.AsArray();
            if (target is null)
                throw new QueryParseException("Join target required.");
            var left = join[DslFields.JoinLeft]?.AsArray();
            if (left is null)
                throw new QueryParseException("Join left required.");
            var right = join[DslFields.JoinRight]?.AsArray();
            if (right is null)
                throw new QueryParseException("Join right required.");

            var joinExpression = new JoinExpression
            {
                Target = target.Select(node => node!.ToString()).ToArray(),
                Left = left.Select(node => node!.ToString()).ToArray(),
                Right = right.Select(node => node!.ToString()).ToArray()
            };
            
            joinList.Add(joinExpression);
            
            var joinType = join[DslFields.JoinType]?.ToString();
            if (joinType is null) continue;
            joinExpression.JoinType = Enum.Parse<JoinType>(joinType, true);
        }
        
        return joinList.ToArray();
    }

    private static GroupExpression? ParseGroup(JsonNode root)
    {
        var group = root[DslFields.Group];
        if (group is null) return null;
        
        var fields = group[DslFields.Fields]?.AsArray();
        if (fields is null) throw new QueryParseException("Group must have fields");

        try
        {
            var groupExpression = new GroupExpression
            {
                Fields = fields.Select(node => node!.AsArray()
                    .Select(f => f!.ToString()).ToArray()).ToArray(),
            };
            
            var aggregates = group[DslFields.Aggregates]?.AsArray();
            if (aggregates is null) return groupExpression;
            
            var aggregateList = new List<AggregateExpression>();
            foreach (var aggregate in aggregates)
            {
                var field = aggregate![DslFields.Field]?.AsArray();
                if (field is null)
                    throw new QueryParseException("Aggregate must have field");
                var alias = aggregate[DslFields.Alias]?.ToString();
                var function = aggregate[DslFields.Function]?.ToString();
                if (function is null)
                    throw new QueryParseException("Aggregate must have function");
                aggregateList.Add(new AggregateExpression
                {
                    Field = field.Select(f => f!.ToString()).ToArray(),
                    Alias = alias,
                    Function = Enum.Parse<AggregateFunction>(function, true),
                });
            }
            groupExpression.Aggregates = aggregateList.ToArray();

            return groupExpression;
        }
        catch (Exception e)
        {
            throw ParseException(e);
        }
    }

    private static FilterExpression? ParseFilter(JsonNode? root)
    {
        if (root is null) return null;

        try
        {
            var obj = root.AsObject();

            if (obj.ContainsKey(DslFields.Field))
            {
                var oper = obj[DslFields.Operator] 
                           ?? throw new QueryParseException("Binary compare operator required.");
                var values = obj[DslFields.Values]?.AsArray().Select(node => node!.ToString()).ToArray()
                            ?? throw new QueryParseException("Binary compare value required.");
                var field = obj[DslFields.Field]!.AsArray();
                
                CompareOperator op = oper.ToString() switch
                {
                    ">" => CompareOperator.More,
                    "<" => CompareOperator.Less,
                    "<=" => CompareOperator.LessEqual,
                    ">=" => CompareOperator.MoreEqual,
                    "==" => CompareOperator.Equal,
                    "!=" => CompareOperator.NotEqual,
                    "in" => CompareOperator.In,
                    "not in" => CompareOperator.NotIn,
                    "between" => CompareOperator.Between,
                    "not between" => CompareOperator.NotBetween,
                    "null" => CompareOperator.Null,
                    "not null" => CompareOperator.NotNull,
                    "starts" => CompareOperator.Starts,
                    "not starts" => CompareOperator.NotStarts,
                    "ends" => CompareOperator.Ends,
                    "not ends" => CompareOperator.NotEnds,
                    _ => throw new QueryParseException("Unrecognized binary compare operator.")
                };

                if (op is CompareOperator.More or CompareOperator.MoreEqual
                        or CompareOperator.Less or CompareOperator.LessEqual
                        or CompareOperator.Equal or CompareOperator.NotEqual
                    && values.Length != 1)
                {
                    throw new QueryParseException("Binary operator requires only one value.");
                }

                if (op is CompareOperator.Null or CompareOperator.NotNull
                    && values.Length != 0)
                {
                    throw new QueryParseException("Binary operator requires zero values.");
                }

                if (op is CompareOperator.Between or CompareOperator.NotBetween
                    && values.Length != 2)
                {
                    throw new QueryParseException("Binary operator requires two values.");
                }

                return new BinaryFilter()
                {
                    Field = field.Select(f => f!.ToString()).ToArray(),
                    Operator = op,
                    Values = values,
                };
            }

            if (obj.ContainsKey(DslFields.Not))
            {
                var notFilter = ParseFilter(obj[DslFields.Not]);
                if (notFilter is null) throw new QueryParseException("Not filter does not contain inner filter.");

                return new NotFilter()
                {
                    FilterExpression = notFilter
                };
            }

            if (obj.ContainsKey(DslFields.And))
            {
                if (obj[DslFields.And] is not JsonArray andFilter )
                {
                    throw new QueryParseException("And filter does not contain inner filters.");
                }
                
                if (andFilter.Count <= 1) 
                    throw new QueryParseException("And filter must contain at least 2 inner filters.");

                var filters = andFilter.Select(ParseFilter).ToArray();
                if (filters.Contains(null)) 
                    throw new QueryParseException("Error while parsing and filter inner filters.");
                
                return new LogicalFilter()
                {
                    Operator = LogicalOperator.And,
                    Filters = filters!
                };
            }
            
            if (obj.ContainsKey(DslFields.Or))
            {
                if (obj[DslFields.Or] is not JsonArray orFilter )
                {
                    throw new QueryParseException("Or filter does not contain inner filters.");
                }
                
                if (orFilter.Count <= 1) 
                    throw new QueryParseException("Or filter must contain at least 2 inner filters.");

                var filters = orFilter.Select(ParseFilter).ToArray();
                if (filters.Contains(null)) 
                    throw new QueryParseException("Error while parsing or filter inner filters.");
                
                return new LogicalFilter()
                {
                    Operator = LogicalOperator.Or,
                    Filters = filters!
                };
            }
            
            throw new QueryParseException("Unknown filter.");
        }
        catch (Exception e)
        {
            throw ParseException(e);
        }
    }
    
    private static SortExpression[]? ParseSorts(JsonNode root)
    {
        var sortArray = root[DslFields.Sort]?.AsArray();
        if (sortArray is null) return null;
        var sorts = new List<SortExpression>();
        try
        {
            foreach (var node in sortArray)
            {
                var field = node![DslFields.Field]?.AsArray() ??
                            throw new QueryParseException("Sort field required.");
                var descending = node[DslFields.Descending]?.GetValue<bool>()
                    ?? throw new QueryParseException("Sort desc required.");
                
                sorts.Add(new SortExpression()
                {
                    Field = field.Select(f => f!.ToString()).ToArray(),
                    Descending = descending
                });
            }

            return sorts.ToArray();
        }
        catch (Exception e)
        {
            throw ParseException(e);
        }
    }
    
    private static Union<FromExpression, QueryModel> ParseFrom(JsonNode root)
    {
        var from = root[DslFields.From] ?? throw new QueryParseException("From required.");

        if (from is JsonObject obj)
        {
            return Parse(obj);
        }

        if (from is JsonArray array)
        {
            var res = array.Select(node => node!.ToString()).ToArray();
            if (res.Length == 0)
                throw new QueryParseException("From must contain at least one value.");
            return new FromExpression { Values = res };
        }
        
        throw new QueryParseException("Invalid from.");
    }

    private static SelectExpression[] ParseSelects(JsonNode root)
    {
        var selections = new List<SelectExpression>();
        try
        {
            foreach (var node in root[DslFields.Select]!.AsArray())
            {
                var field = node![DslFields.Field]?.AsArray() ??
                            throw new QueryParseException("Selection field required.");
                var alias = node[DslFields.Alias]?.ToString();
                
                selections.Add(new SelectExpression()
                {
                    Field = field.Select(f => f!.ToString()).ToArray(),
                    Alias = alias
                });
            }

            return selections.ToArray();
        }
        catch (Exception e)
        {
            throw ParseException(e);
        }
    }

    private static QueryParseException ParseException(Exception inner)
    {
        return new QueryParseException("Unable to parse JSON", inner);
    }
}