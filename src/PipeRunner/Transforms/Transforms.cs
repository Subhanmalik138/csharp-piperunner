using PipeRunner.Expressions;

namespace PipeRunner.Transforms;

/// <summary>Builds the transform for a validated step definition.</summary>
public static class TransformFactory
{
    public static ITransform Build(StepDefinition step) => step.Type switch
    {
        "filter" => new FilterTransform(step.Where!),
        "map" => new MapTransform(step.Set ?? new Dictionary<string, string>(), step.Remove),
        "rename" => new RenameTransform(step.Rename!),
        "sort" => new SortTransform(step.By!, step.Desc),
        "limit" => new LimitTransform(step.Count!.Value, step.Offset ?? 0),
        "dedupe" => new DedupeTransform(step.Keys!),
        "aggregate" => new AggregateTransform(step.GroupBy ?? Array.Empty<string>(), step.Aggregations!),
        _ => throw new PipelineException($"Unsupported step type '{step.Type}'."),
    };
}

/// <summary>Keeps only rows where the expression is truthy.</summary>
public sealed class FilterTransform : ITransform
{
    private readonly Expr _condition;

    public FilterTransform(string where) => _condition = ExpressionParser.Parse(where);

    public IEnumerable<Row> Apply(IEnumerable<Row> input)
    {
        foreach (var row in input)
        {
            if (Values.Truthy(_condition.Eval(row)))
                yield return row;
        }
    }
}

/// <summary>Sets fields from expressions and/or removes fields.</summary>
public sealed class MapTransform : ITransform
{
    private readonly List<(string Field, Expr Expression)> _set;
    private readonly IReadOnlyList<string>? _remove;

    public MapTransform(Dictionary<string, string> set, IReadOnlyList<string>? remove)
    {
        _set = set.Select(kv => (kv.Key, ExpressionParser.Parse(kv.Value))).ToList();
        _remove = remove;
    }

    public IEnumerable<Row> Apply(IEnumerable<Row> input)
    {
        foreach (var row in input)
        {
            var copy = row.Clone();
            foreach (var (field, expression) in _set)
                copy[field] = expression.Eval(copy);
            if (_remove is not null)
            {
                foreach (var field in _remove)
                    copy.Remove(field);
            }
            yield return copy;
        }
    }
}

/// <summary>Renames fields, keeping column order.</summary>
public sealed class RenameTransform : ITransform
{
    private readonly Dictionary<string, string> _rename;

    public RenameTransform(Dictionary<string, string> rename) => _rename = rename;

    public IEnumerable<Row> Apply(IEnumerable<Row> input)
    {
        foreach (var row in input)
        {
            var copy = row.Clone();
            foreach (var (oldName, newName) in _rename)
                copy.Rename(oldName, newName);
            yield return copy;
        }
    }
}

/// <summary>Stable sort by one field, numeric-aware. Materializes its input.</summary>
public sealed class SortTransform : ITransform
{
    private readonly string _by;
    private readonly bool _desc;

    public SortTransform(string by, bool desc)
    {
        _by = by;
        _desc = desc;
    }

    public IEnumerable<Row> Apply(IEnumerable<Row> input)
    {
        var rows = input.ToList();
        var ordered = _desc
            ? rows.OrderByDescending(r => r[_by], Comparer<object?>.Create(Values.Compare))
            : rows.OrderBy(r => r[_by], Comparer<object?>.Create(Values.Compare));
        return ordered;
    }
}

/// <summary>Skips an offset, then takes at most count rows.</summary>
public sealed class LimitTransform : ITransform
{
    private readonly int _count;
    private readonly int _offset;

    public LimitTransform(int count, int offset)
    {
        _count = count;
        _offset = offset;
    }

    public IEnumerable<Row> Apply(IEnumerable<Row> input) => input.Skip(_offset).Take(_count);
}

/// <summary>Drops later rows whose key fields repeat an earlier row's.</summary>
public sealed class DedupeTransform : ITransform
{
    private readonly IReadOnlyList<string> _keys;

    public DedupeTransform(IReadOnlyList<string> keys) => _keys = keys;

    public IEnumerable<Row> Apply(IEnumerable<Row> input)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in input)
        {
            var key = string.Join("\u001f", _keys.Select(k => TypeTag(row[k])));
            if (seen.Add(key))
                yield return row;
        }
    }

    private static string TypeTag(object? value) => value switch
    {
        null => "null:",
        long l => $"long:{l}",
        double d => $"double:{d}",
        bool b => $"bool:{b}",
        string s => $"string:{s}",
        _ => $"other:{value}",
    };
}

/// <summary>
/// Groups rows and computes count/sum/avg/min/max per group. Materializes
/// its input; groups come out in first-seen order.
/// </summary>
public sealed class AggregateTransform : ITransform
{
    private readonly IReadOnlyList<string> _groupBy;
    private readonly IReadOnlyList<AggregationDefinition> _aggregations;

    public AggregateTransform(IReadOnlyList<string> groupBy, IReadOnlyList<AggregationDefinition> aggregations)
    {
        _groupBy = groupBy;
        _aggregations = aggregations;
    }

    public IEnumerable<Row> Apply(IEnumerable<Row> input)
    {
        var groups = new Dictionary<string, List<Row>>(StringComparer.Ordinal);
        var groupKeys = new Dictionary<string, Row>(StringComparer.Ordinal);

        foreach (var row in input)
        {
            var key = string.Join("\u001f", _groupBy.Select(k => TypeTag(row[k])));
            if (!groups.TryGetValue(key, out var members))
            {
                members = new List<Row>();
                groups[key] = members;
                var keyRow = new Row();
                foreach (var field in _groupBy)
                    keyRow[field] = row[field];
                groupKeys[key] = keyRow;
            }
            members.Add(row);
        }

        foreach (var (key, members) in groups)
        {
            var output = groupKeys[key].Clone();
            foreach (var aggregation in _aggregations)
                output[aggregation.As] = Compute(aggregation, members);
            yield return output;
        }
    }

    private static string TypeTag(object? value) => value switch
    {
        null => "null:",
        long l => $"long:{l}",
        double d => $"double:{d}",
        bool b => $"bool:{b}",
        string s => $"string:{s}",
        _ => $"other:{value}",
    };

    private static object? Compute(AggregationDefinition aggregation, List<Row> members) =>
        aggregation.Function switch
        {
            "count" => (long)members.Count,
            "sum" => Sum(members, aggregation.Field),
            "avg" => Average(members, aggregation.Field),
            "min" => Extremum(members, aggregation.Field, min: true),
            "max" => Extremum(members, aggregation.Field, min: false),
            _ => throw new PipelineException($"Unknown aggregation '{aggregation.Function}'."),
        };

    private static object? Sum(List<Row> members, string field)
    {
        double total = 0;
        var anyLong = true;
        var any = false;
        foreach (var row in members)
        {
            var number = Values.ToNumber(row[field]);
            if (number is null)
                continue;
            any = true;
            if (row[field] is not long)
                anyLong = false;
            total += number.Value;
        }
        if (!any)
            return null;
        // NOTE: no ternary — `cond ? (long)total : total` widens the long to double.
        if (anyLong && total == Math.Truncate(total))
            return (long)total;
        return total;
    }

    private static object? Average(List<Row> members, string field)
    {
        double total = 0;
        var count = 0;
        foreach (var row in members)
        {
            var number = Values.ToNumber(row[field]);
            if (number is null)
                continue;
            total += number.Value;
            count++;
        }
        return count == 0 ? null : total / count;
    }

    private static object? Extremum(List<Row> members, string field, bool min)
    {
        object? best = null;
        foreach (var row in members)
        {
            var value = row[field];
            if (value is null)
                continue;
            if (best is null)
            {
                best = value;
                continue;
            }
            var comparison = Values.Compare(value, best);
            if ((min && comparison < 0) || (!min && comparison > 0))
                best = value;
        }
        return best;
    }
}
