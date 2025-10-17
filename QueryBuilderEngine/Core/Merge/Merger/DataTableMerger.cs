using System.Data;

namespace QueryBuilderEngine.Core.Merge.Merger;

public class DataTableMerger : IDataTableMerger
{
    public DataTable Merge(DataTable dataTable1, DataTable dataTable2, MergeType mergeType)
    {
        return mergeType switch
        {
            MergeType.RightInclude => IncludeToFirst(dataTable2, dataTable1),
            MergeType.LeftInclude => IncludeToFirst(dataTable1, dataTable2),
            MergeType.FullInclude => MergeFullInclude(dataTable1, dataTable2),
            MergeType.RightExclude => ExcludeFromFirst(dataTable2, dataTable1),
            MergeType.LeftExclude => ExcludeFromFirst(dataTable1, dataTable2),
            MergeType.FullExclude => MergeFullExclude(dataTable1, dataTable2),
            _ => throw new NotImplementedException(),
        };
    }

    private DataTable MergeFullInclude(DataTable dataTable1, DataTable dataTable2)
    {
        // Combine columns from both tables, then append all rows from both.
        var result = new DataTable();

        var added = new HashSet<string>(StringComparer.Ordinal);
        foreach (DataColumn col in dataTable1.Columns)
        {
            result.Columns.Add(col.ColumnName, typeof(object));
            added.Add(col.ColumnName);
        }
        foreach (DataColumn col in dataTable2.Columns)
        {
            if (added.Contains(col.ColumnName)) continue;
            result.Columns.Add(col.ColumnName, typeof(object));
            added.Add(col.ColumnName);
        }

        // Rows from first table
        foreach (DataRow row in dataTable1.Rows)
        {
            var newRow = result.NewRow();
            foreach (DataColumn col in result.Columns)
            {
                newRow[col.ColumnName] = dataTable1.Columns.Contains(col.ColumnName)
                    ? row[col.ColumnName]
                    : DBNull.Value;
            }
            result.Rows.Add(newRow);
        }

        // Rows from second table
        foreach (DataRow row in dataTable2.Rows)
        {
            var newRow = result.NewRow();
            foreach (DataColumn col in result.Columns)
            {
                newRow[col.ColumnName] = dataTable2.Columns.Contains(col.ColumnName)
                    ? row[col.ColumnName]
                    : DBNull.Value;
            }
            result.Rows.Add(newRow);
        }

        return result;
    }

    private DataTable MergeFullExclude(DataTable dataTable1, DataTable dataTable2)
    {
        // Schema = columns present only in one table or the other (symmetric difference)
        var result = new DataTable();

        var cols1 = new HashSet<string>(StringComparer.Ordinal);
        var cols2 = new HashSet<string>(StringComparer.Ordinal);
        foreach (DataColumn c in dataTable1.Columns) cols1.Add(c.ColumnName);
        foreach (DataColumn c in dataTable2.Columns) cols2.Add(c.ColumnName);

        var exclusive1 = new List<string>();
        foreach (DataColumn c in dataTable1.Columns)
        {
            if (!cols2.Contains(c.ColumnName)) exclusive1.Add(c.ColumnName);
        }
        var exclusive2 = new List<string>();
        foreach (DataColumn c in dataTable2.Columns)
        {
            if (!cols1.Contains(c.ColumnName)) exclusive2.Add(c.ColumnName);
        }

        foreach (var name in exclusive1) result.Columns.Add(name, typeof(object));
        foreach (var name in exclusive2) result.Columns.Add(name, typeof(object));

        // Rows from first table: values only for exclusive1 columns; exclusive2 are null
        foreach (DataRow row in dataTable1.Rows)
        {
            var newRow = result.NewRow();
            foreach (var name in exclusive1) newRow[name] = row[name];
            foreach (var name in exclusive2) newRow[name] = DBNull.Value;
            result.Rows.Add(newRow);
        }

        // Rows from second table: values only for exclusive2 columns; exclusive1 are null
        foreach (DataRow row in dataTable2.Rows)
        {
            var newRow = result.NewRow();
            foreach (var name in exclusive1) newRow[name] = DBNull.Value;
            foreach (var name in exclusive2) newRow[name] = row[name];
            result.Rows.Add(newRow);
        }

        return result;
    }

    private DataTable IncludeToFirst(DataTable dataTable1, DataTable dataTable2)
    {
        // Result schema and all rows of the first argument.
        // Plus rows from the second argument that have at least one non-null value
        // in the columns common with the first; missing columns filled with nulls.

        var result = new DataTable();
        var firstCols = new List<string>();
        foreach (DataColumn col in dataTable1.Columns)
        {
            result.Columns.Add(col.ColumnName, typeof(object));
            firstCols.Add(col.ColumnName);
        }

        // Add all rows from first as-is
        foreach (DataRow row in dataTable1.Rows)
        {
            var newRow = result.NewRow();
            foreach (var name in firstCols)
            {
                newRow[name] = row[name];
            }
            result.Rows.Add(newRow);
        }

        // Determine common columns
        var secondHas = new HashSet<string>(StringComparer.Ordinal);
        foreach (DataColumn c in dataTable2.Columns) 
            secondHas.Add(c.ColumnName);
        
        var common = new List<string>();
        foreach (var name in firstCols)
        {
            if (secondHas.Contains(name)) common.Add(name);
        }

        // Append qualifying rows from first
        foreach (DataRow row in dataTable2.Rows)
        {
            bool hasAny = false;
            foreach (var name in common)
            {
                var value = row[name];
                if (value is not null and not DBNull)
                {
                    hasAny = true;
                    break;
                }
            }
            if (!hasAny) continue;

            var newRow = result.NewRow();
            foreach (var name in firstCols)
            {
                newRow[name] = secondHas.Contains(name) ? row[name] : DBNull.Value;
            }
            result.Rows.Add(newRow);
        }

        return result;
    }

    private DataTable ExcludeFromFirst(DataTable dataTable1, DataTable dataTable2)
    {
        // Result has columns present in the first argument but not in the second.
        // Rows are taken from the first argument, projected to those columns.
        var secondCols = new HashSet<string>(StringComparer.Ordinal);
        foreach (DataColumn c in dataTable2.Columns) secondCols.Add(c.ColumnName);

        var result = new DataTable();
        var kept = new List<string>();
        foreach (DataColumn c in dataTable1.Columns)
        {
            if (secondCols.Contains(c.ColumnName)) continue;
            result.Columns.Add(c.ColumnName, typeof(object));
            kept.Add(c.ColumnName);
        }

        foreach (DataRow row in dataTable1.Rows)
        {
            var newRow = result.NewRow();
            foreach (var name in kept)
            {
                newRow[name] = row[name];
            }
            result.Rows.Add(newRow);
        }

        return result;
    }
}