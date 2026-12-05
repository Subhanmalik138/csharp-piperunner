# PipeRunner

A declarative ETL pipeline runner for .NET. Describe a data pipeline as JSON —
one source, a list of transform steps, one sink — and PipeRunner streams rows
through it without loading the whole dataset into memory.

```json
{
  "name": "big-orders",
  "source": { "type": "csv", "path": "orders.csv" },
  "steps": [
    { "type": "filter", "where": "amount > 100" },
    { "type": "map", "set": { "amount_usd": "amount * 1.1" } },
    { "type": "sort", "by": "amount", "desc": true },
    { "type": "limit", "count": 10 }
  ],
  "sink": { "type": "csv", "path": "big-orders.csv" }
}
```

```bash
dotnet run --project src/PipeRunner -- run examples/big-orders.json
# Done: 'big-orders' — 5 row(s) in, 2 row(s) out in 66 ms.
```

## Why this exists

Small data jobs — clean a CSV export, reshape an API response, roll up a log
file — usually end up as one-off scripts that are hard to rerun, hard to
review, and silently wrong when the input changes shape. PipeRunner makes the
job a checked-in, validated definition: the pipeline file is the whole spec,
every run is journaled, and the same file runs the same way on any machine.

## Design decisions

- **Streaming first.** Sources yield rows lazily and most transforms are
  lazy too, so a million-row CSV never sits in memory at once. Only `sort`
  and `aggregate` materialize their input, which is inherent to what they do.
- **One scalar type system.** Every value is null, string, long, double or
  bool. Sources infer these types on the way in, so expressions, transforms
  and sinks never disagree about what a cell is — and integers stay integers
  instead of silently becoming floats.
- **Validation before execution.** The loader collects every problem in a
  pipeline file (unknown step type, missing `where`, bad aggregation) and
  reports them together, so a typo fails fast with one useful error list
  instead of dying halfway through a run.
- **Zero external dependencies.** Everything is .NET 8 standard library:
  `System.Text.Json`, `HttpClient`, plain file I/O. Nothing to restore
  beyond the SDK, nothing to audit.

## Sources

| Type | Description |
| ---- | ----------- |
| `csv` | Streaming RFC 4180 reader: quoted fields, escaped quotes, configurable delimiter, header row, per-cell type inference. |
| `jsonl` | One JSON object per line; nested values kept as raw JSON text. |
| `http` | GETs a URL and parses the body as a JSON array (`format: "json-array"`) or JSON Lines (`format: "jsonl"`). |

Relative `path` values resolve against the directory containing the pipeline file.

## Transform steps

| Step | What it does |
| ---- | ------------ |
| `filter` | Keeps rows where `where` is truthy: `{ "type": "filter", "where": "amount > 100 && region == 'north'" }` |
| `map` | Sets fields from expressions and/or removes fields: `{ "type": "map", "set": { "total": "amount * 1.1" }, "remove": ["raw"] }`. Later `set` entries can reference earlier ones. |
| `rename` | Renames fields, keeping column order. |
| `sort` | Stable sort by one field, numeric-aware: `{ "type": "sort", "by": "amount", "desc": true }` |
| `limit` | `count` rows after an optional `offset`. |
| `dedupe` | Drops later rows repeating the `keys` values. Values are type-tagged, so `1` and `"1"` are different keys. |
| `aggregate` | Groups by `groupBy` and computes `count`, `sum`, `avg`, `min`, `max`. With no `groupBy` it aggregates the whole stream into one row. |

## Expression language

Available in `filter` conditions and `map` values:

- Field references (`amount`, `region`), literals (`42`, `2.5`, `'text'`, `true`, `null`)
- Arithmetic `+ - * / %` — `+` concatenates when either side is text; division or modulo by zero yields null, never Infinity
- Comparisons `== != < <= > >=` — numbers compare numerically across long/double; null never orders against a value
- Logic `&& || !` with short-circuiting
- Functions: `upper`, `lower`, `trim`, `len`, `abs`, `round`, `coalesce`, `contains`, `startsWith`, `endsWith`

```json
{ "type": "filter", "where": "contains(email, '@') && coalesce(score, 0) >= 50" }
```

## Sinks

| Type | Description |
| ---- | ----------- |
| `csv` | Header from the first row's columns, RFC 4180 escaping. |
| `jsonl` | One JSON object per row. |
| `console` | Aligned table (first 100 rows) with a row count. |
| `null` | Discards rows, counts them — useful for validating a pipeline's output shape. |

## Commands

```bash
# Check a pipeline definition without running it (exit 1 on any problem)
piperunner validate examples/big-orders.json

# Show the pipeline's stages in plain language
piperunner describe examples/big-orders.json

# Execute it; --dry-run counts the output without writing the sink
piperunner run examples/big-orders.json [--dry-run]

# List recent runs from the .piperunner/runs.jsonl journal
piperunner runs [--limit 10]
```

Every run — success or failure — is appended to `.piperunner/runs.jsonl` in
the working directory with its timestamp, row counts, duration and error, so
a pipeline's history shows what broke and when.

## Examples

- `examples/orders.csv` — sample orders to play with.
- `examples/big-orders.json` — filter, enrich, sort and cap the orders.
- `examples/regional-totals.json` — aggregate totals per region into JSONL.

## Run the tests

```bash
dotnet test
```

74 xUnit tests cover value coercion, the CSV/JSONL parsers, the expression
language, every transform, every sink, pipeline validation, the HTTP source
(via an in-memory handler) and full end-to-end runs.

## Requirements

- .NET 8 SDK
