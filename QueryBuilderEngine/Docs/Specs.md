## Example
```json
{
  "select": [
    {
      "field": ["column1"],
      "alias": "col1"
    },
    {
      "field": ["column2"]
    }
  ],
  "from": ["database", "collection"],
  "joins": [
    {
      "target": ["target_table"],
      "type": "inner",
      "right": ["source_table", "col"],
      "left": ["target_table", "col"]
    },
    {
      "target": ["target_table"],
      "right": ["source_table", "col"],
      "left": ["target_table", "col"]
    }
  ],
  "filter": {
    "and": [
      {
        "not": { "field": ["name"], "op": "<=", "values": [30] }
      },
      { "field": ["name"], "op": ">", "values": [30] }
    ]
  },
  "group": {
    "fields": [["field1"], ["field2"], ["field3"]],
    "aggregates": [
      {
        "function": "sum",
        "field": ["field1"],
        "alias": "alias1"
      },
      {
        "function": "count",
        "field": ["field2"],
        "alias": "alias2"
      }
    ]
  },
  "sort": [{ "field":  ["name"], "desc": true }],
  "limit": {
    "skip": 12,
    "take": 23
  },
  "distinct": true
}
```