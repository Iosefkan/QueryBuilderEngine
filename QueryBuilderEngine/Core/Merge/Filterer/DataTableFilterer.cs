using System.Collections;
using System.Data;
using System.Globalization;
using QueryBuilderEngine.Core.IR;
using QueryBuilderEngine.Core.IR.Filters;

namespace QueryBuilderEngine.Core.Merge.Filterer;

public class DataTableFilterer : IDataTableFilterer
{
    public DataTable Filter(DataTable dataTable, MergeQueryModel mergeQuery)
    {
        var rows = dataTable.AsEnumerable();
        
        if (mergeQuery.Filter is not null)
        {
            rows = rows.Where(r => EvaluateFilter(r, mergeQuery.Filter, dataTable));
        }
        
        var projectedTable = Project(rows, dataTable, mergeQuery.Selects);
        var projectedRows = projectedTable.AsEnumerable().ToList();
        
        if (mergeQuery.Distinct is { Value: true })
        {
            projectedRows = Distinct(projectedRows);
        }
        
        if (mergeQuery.Sorts is { Length: > 0 })
        {
            projectedRows = Sort(projectedRows.ToList(), projectedTable, mergeQuery.Sorts);
        }

        if (mergeQuery.Limit is null)
        {
            return ToDataTable(projectedRows, projectedTable);
        }

        var limit = mergeQuery.Limit;
        if (limit.Skip is > 0)
        {
            projectedRows = projectedRows.Slice(limit.Skip.Value, projectedRows.Count - limit.Skip.Value);
        }
        if (limit.Take is >= 0)
        {
            projectedRows = projectedRows.Slice(0, limit.Take.Value);
        }

        return ToDataTable(projectedRows, projectedTable);
    }

    private static bool EvaluateFilter(DataRow row, FilterExpression expr, DataTable table)
    {
        switch (expr)
        {
            case BinaryFilter bf:
                return EvaluateBinary(row, table, bf);
            case LogicalFilter lf:
                if (lf.Operator == LogicalOperator.And)
                {
                    foreach (var f in lf.Filters)
                    {
                        if (!EvaluateFilter(row, f, table)) return false;
                    }
                    return true;
                }
                
                if (lf.Operator == LogicalOperator.Or)
                {
                    foreach (var f in lf.Filters)
                    {
                        if (EvaluateFilter(row, f, table)) return true;
                    }
                    return false;
                }

                throw new NotSupportedException();
            case NotFilter nf:
                return !EvaluateFilter(row, nf.FilterExpression, table);
            default:
                return true;
        }
    }

    private static bool EvaluateBinary(DataRow row, DataTable table, BinaryFilter filter)
    {
        var colName = ResolveColumnName(filter.Field, table);
        if (colName is null) return false;
        
        object? left = row[colName];
        if (left is DBNull) left = null;

        switch (filter.Operator)
        {
            case CompareOperator.Null:
                return left is null;
            case CompareOperator.NotNull:
                return left is not null;
        }
        
        var values = filter.Values;

        switch (filter.Operator)
        {
            case CompareOperator.Equal:
                return Compare(left, values.First()) == 0;
            case CompareOperator.NotEqual:
                return Compare(left, values.First()) != 0;
            case CompareOperator.More:
                return Compare(left, values.First()) > 0;
            case CompareOperator.MoreEqual:
                return Compare(left, values.First()) >= 0;
            case CompareOperator.Less:
                return Compare(left, values.First()) < 0;
            case CompareOperator.LessEqual:
                return Compare(left, values.First()) <= 0;
            case CompareOperator.In:
                return InSet(left, values, true);
            case CompareOperator.NotIn:
                return InSet(left, values, false);
            case CompareOperator.Between:
                return Between(left, values, true);
            case CompareOperator.NotBetween:
                return Between(left, values, false);
            case CompareOperator.Starts:
                return StartsWith(left, values.First());
            case CompareOperator.NotStarts:
                return StartsWith(left, values.First(), true);
            case CompareOperator.Ends:
                return EndsWith(left, values.First());
            case CompareOperator.NotEnds:
                return EndsWith(left, values.First(), true);
            case CompareOperator.Contains:
                return Contains(left, values.First());
            case CompareOperator.NotContains:
                return Contains(left, values.First(), true);
            default:
                throw new NotSupportedException();
        }
    }

    private static string? ResolveColumnName(string[] fieldPath, DataTable table)
    {
        var joined = string.Join('.', fieldPath);
        if (table.Columns.Contains(joined)) return joined;
        
        foreach (DataColumn c in table.Columns)
        {
            if (string.Equals(c.ColumnName, joined, StringComparison.OrdinalIgnoreCase))
                return c.ColumnName;
        }
        
        var last = fieldPath.Length > 0 ? fieldPath[^1] : null;
        if (last is null) return null;
        if (table.Columns.Contains(last)) return last;
        foreach (DataColumn c in table.Columns)
        {
            if (string.Equals(c.ColumnName, last, StringComparison.OrdinalIgnoreCase))
                return c.ColumnName;
        }
        return null;
    }

    private static int Compare(object? left, string? rightRaw)
    {
        if (left is null && rightRaw is null) return 0;
        if (left is null) return -1;
        if (rightRaw is null) return 1;
        
        if (TryConvertDecimal(left, out var ld) && decimal.TryParse(rightRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var rd))
        {
            return ld.CompareTo(rd);
        }
        
        if (TryConvertDateTime(left, out var lt) && DateTime.TryParse(rightRaw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var rt))
        {
            return lt.CompareTo(rt);
        }
        
        if (TryConvertBool(left, out var lb) && bool.TryParse(rightRaw, out var rb))
        {
            return lb.CompareTo(rb);
        }
        
        var ls = Convert.ToString(left, CultureInfo.InvariantCulture) ?? string.Empty;
        return string.Compare(ls, rightRaw, StringComparison.OrdinalIgnoreCase);
    }

    private static bool InSet(object? left, IEnumerable<string> values, bool positive)
    {
        foreach (var v in values)
        {
            if (Compare(left, v) == 0)
            {
                return positive;
            }
        }
        return !positive;
    }

    private static bool Between(object? left, string[] values, bool positive)
    {
        if (values.Length != 2) return !positive;
        var c1 = Compare(left, values[0]);
        var c2 = Compare(left, values[1]);
        var inside = c1 >= 0 && c2 <= 0;
        return positive ? inside : !inside;
    }
    
    private static bool StartsWith(object? left, string? right, bool negate = false)
    {
        var ls = left is null ? string.Empty : Convert.ToString(left, CultureInfo.InvariantCulture) ?? string.Empty;
        var rs = right ?? string.Empty;
        var res = ls.StartsWith(rs, StringComparison.OrdinalIgnoreCase);
        return negate ? !res : res;
    }

    private static bool EndsWith(object? left, string? right, bool negate = false)
    {
        var ls = left is null ? string.Empty : Convert.ToString(left, CultureInfo.InvariantCulture) ?? string.Empty;
        var rs = right ?? string.Empty;
        var res = ls.EndsWith(rs, StringComparison.OrdinalIgnoreCase);
        return negate ? !res : res;
    }

    private static bool Contains(object? left, string? right, bool negate = false)
    {
        var ls = left is null ? string.Empty : Convert.ToString(left, CultureInfo.InvariantCulture) ?? string.Empty;
        var rs = right ?? string.Empty;
        var res = ls.Contains(rs, StringComparison.OrdinalIgnoreCase);
        return negate ? !res : res;
    }

    private static bool TryConvertDecimal(object value, out decimal result)
    {
        try
        {
            result = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            result = 0;
            return false;
        }
    }

    private static bool TryConvertDateTime(object value, out DateTime result)
    {
        try
        {
            result = Convert.ToDateTime(value, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            result = default;
            return false;
        }
    }

    private static bool TryConvertBool(object value, out bool result)
    {
        try
        {
            if (value is bool b)
            {
                result = b;
                return true;
            }
            var s = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (bool.TryParse(s, out result)) return true;
            if (s == "1") { result = true; return true; }
            if (s == "0") { result = false; return true; }
            return false;
        }
        catch
        {
            result = false;
            return false;
        }
    }

    private static DataTable Project(IEnumerable<DataRow> rows, DataTable source, SelectExpression[] selects)
    {
        var output = new DataTable();

        foreach (var sel in selects)
        {
            var name = string.IsNullOrWhiteSpace(sel.Alias) 
                ? string.Join('.', sel.Field) 
                : sel.Alias;
            
            var finalName = name;
            var id = 1;
            while (output.Columns.Contains(finalName))
            {
                finalName = name + "_" + id++;
            }
            output.Columns.Add(finalName, typeof(object));
        }

        foreach (var row in rows)
        {
            var newRow = output.NewRow();
            for (int i = 0; i < selects.Length; i++)
            {
                var sel = selects[i];
                var targetName = output.Columns[i].ColumnName;
                var sourceCol = ResolveColumnName(sel.Field, source);
                if (sourceCol is not null && source.Columns.Contains(sourceCol))
                {
                    newRow[targetName] = row[sourceCol];
                    continue;
                }
                newRow[targetName] = DBNull.Value;
            }
            output.Rows.Add(newRow);
        }

        return output;
    }

    private static List<DataRow> Distinct(List<DataRow> rows)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<DataRow>();
        foreach (var row in rows.AsEnumerable())
        {
            var key = BuildRowKey(row);
            if (seen.Add(key))
            {
                list.Add(row);
            }
        }
        return list;
    }

    private static string BuildRowKey(DataRow row)
    {
        var values = new string[row.Table.Columns.Count];
        for (int i = 0; i < row.Table.Columns.Count; i++)
        {
            var v = row[i];
            values[i] = v is null or DBNull 
                ? "<null>" 
                : Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty;
        }
        return string.Join("|", values);
    }

    private static List<DataRow> Sort(List<DataRow> rows, DataTable source, SortExpression[] sorts)
    {
        if (sorts is { Length: <= 0 }) return rows;
        
        IOrderedEnumerable<DataRow>? ordered = null;
        foreach (var s in sorts)
        {
            var col = ResolveColumnName(s.Field, source);
            if (col is null) continue;
            Func<DataRow, object?> keySelector = r => r[col] is DBNull ? null : r[col];
            ordered = ordered is null
                ? s.Descending 
                    ? rows.OrderByDescending(keySelector, DataRowComparer.Instance) 
                    : rows.OrderBy(keySelector, DataRowComparer.Instance)
                : s.Descending 
                    ? ordered.ThenByDescending(keySelector, DataRowComparer.Instance) 
                    : ordered.ThenBy(keySelector, DataRowComparer.Instance);
        }
        return ordered?.ToList() ?? rows;
    }

    private static DataTable ToDataTable(List<DataRow> rows, DataTable source)
    {
        if (rows is { Count: <= 0 }) return new DataTable();
        
        var result = source.Clone();
        foreach (var row in rows)
        {
            result.ImportRow(row);
        }
        return result;
    }
    
    private sealed class DataRowComparer : IComparer<object?>
    {
        public static readonly DataRowComparer Instance = new();
        public int Compare(object? x, object? y)
        {
            if (x is null && y is null) return 0;
            if (x is null) return -1;
            if (y is null) return 1;

            if (TryConvertDecimal(x, out var dx) && TryConvertDecimal(y, out var dy)) 
                return dx.CompareTo(dy);
            if (TryConvertDateTime(x, out var tx) && TryConvertDateTime(y, out var ty)) 
                return tx.CompareTo(ty);
            if (TryConvertBool(x, out var bx) && TryConvertBool(y, out var by)) 
                return bx.CompareTo(by);
            var sx = Convert.ToString(x, CultureInfo.InvariantCulture) ?? string.Empty;
            var sy = Convert.ToString(y, CultureInfo.InvariantCulture) ?? string.Empty;
            return string.Compare(sx, sy, StringComparison.OrdinalIgnoreCase);
        }
    }
}