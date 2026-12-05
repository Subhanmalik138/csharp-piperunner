using System.Text.Json;

namespace PipeRunner;

/// <summary>
/// Parses and validates a pipeline JSON file. Every problem is collected and
/// reported together so a bad pipeline fails with one useful error list
/// instead of dying on the first typo.
/// </summary>
public static class PipelineLoader
{
    private static readonly HashSet<string> SourceTypes = new(StringComparer.OrdinalIgnoreCase) { "csv", "jsonl", "http" };
    private static readonly HashSet<string> SinkTypes = new(StringComparer.OrdinalIgnoreCase) { "csv", "jsonl", "console", "null" };
    private static readonly HashSet<string> StepTypes = new(StringComparer.OrdinalIgnoreCase)
        { "filter", "map", "rename", "sort", "limit", "dedupe", "aggregate" };
    private static readonly HashSet<string> AggregateFunctions = new(StringComparer.OrdinalIgnoreCase)
        { "count", "sum", "avg", "min", "max" };

    public static PipelineDefinition Load(string path)
    {
        var json = File.ReadAllText(path);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new PipelineException($"Invalid JSON in '{path}': {ex.Message}");
        }

        using (document)
        {
            var errors = new List<string>();
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new PipelineException($"Pipeline '{path}' must be a JSON object.");

            var name = RequiredString(root, "name", errors) ?? "pipeline";
            var source = ParseSource(root, errors);
            var steps = ParseSteps(root, errors);
            var sink = ParseSink(root, errors);

            if (errors.Count > 0)
                throw new PipelineException($"Invalid pipeline '{path}':\n  - " + string.Join("\n  - ", errors));

            return new PipelineDefinition(name, source!, steps, sink!);
        }
    }

    private static SourceDefinition? ParseSource(JsonElement root, List<string> errors)
    {
        if (!root.TryGetProperty("source", out var source) || source.ValueKind != JsonValueKind.Object)
        {
            errors.Add("Missing object 'source'.");
            return null;
        }

        var type = RequiredString(source, "type", errors, "source");
        if (type is not null && !SourceTypes.Contains(type))
            errors.Add($"source.type '{type}' is not supported (csv, jsonl, http).");

        var path = OptionalString(source, "path");
        var url = OptionalString(source, "url");
        var delimiter = OptionalString(source, "delimiter") ?? ",";
        var format = OptionalString(source, "format") ?? (type == "http" ? "json-array" : "");

        if (type == "csv" || type == "jsonl")
        {
            if (string.IsNullOrWhiteSpace(path))
                errors.Add($"source.path is required for a '{type}' source.");
        }
        if (type == "http" && string.IsNullOrWhiteSpace(url))
            errors.Add("source.url is required for an 'http' source.");
        if (delimiter.Length != 1)
            errors.Add("source.delimiter must be a single character.");
        if (type == "http" && format is not ("json-array" or "jsonl"))
            errors.Add("source.format for an 'http' source must be 'json-array' or 'jsonl'.");

        return new SourceDefinition(type ?? "", path, url, delimiter, format);
    }

    private static List<StepDefinition> ParseSteps(JsonElement root, List<string> errors)
    {
        var steps = new List<StepDefinition>();
        if (!root.TryGetProperty("steps", out var stepsElement))
            return steps;
        if (stepsElement.ValueKind != JsonValueKind.Array)
        {
            errors.Add("'steps' must be an array.");
            return steps;
        }

        var index = 0;
        foreach (var element in stepsElement.EnumerateArray())
        {
            index++;
            var prefix = $"steps[{index}]";
            if (element.ValueKind != JsonValueKind.Object)
            {
                errors.Add($"{prefix} must be an object.");
                continue;
            }

            var type = RequiredString(element, "type", errors, prefix);
            if (type is null)
                continue;
            if (!StepTypes.Contains(type))
            {
                errors.Add($"{prefix}.type '{type}' is not supported.");
                continue;
            }

            var where = OptionalString(element, "where");
            var set = OptionalStringMap(element, "set", errors, prefix);
            var remove = OptionalStringArray(element, "remove", errors, prefix);
            var rename = OptionalStringMap(element, "rename", errors, prefix);
            var by = OptionalString(element, "by");
            var desc = OptionalBool(element, "desc") ?? false;
            var count = OptionalInt(element, "count", errors, prefix);
            var offset = OptionalInt(element, "offset", errors, prefix);
            var keys = OptionalStringArray(element, "keys", errors, prefix);
            var groupBy = OptionalStringArray(element, "groupBy", errors, prefix);
            var aggregations = ParseAggregations(element, errors, prefix);

            switch (type.ToLowerInvariant())
            {
                case "filter" when string.IsNullOrWhiteSpace(where):
                    errors.Add($"{prefix}.where is required for a 'filter' step.");
                    break;
                case "map" when (set is null || set.Count == 0) && (remove is null || remove.Count == 0):
                    errors.Add($"{prefix} needs 'set' and/or 'remove' for a 'map' step.");
                    break;
                case "rename" when rename is null || rename.Count == 0:
                    errors.Add($"{prefix}.rename is required for a 'rename' step.");
                    break;
                case "sort" when string.IsNullOrWhiteSpace(by):
                    errors.Add($"{prefix}.by is required for a 'sort' step.");
                    break;
                case "limit" when count is null:
                    errors.Add($"{prefix}.count is required for a 'limit' step.");
                    break;
                case "limit" when count < 0:
                    errors.Add($"{prefix}.count must be >= 0.");
                    break;
                case "dedupe" when keys is null || keys.Count == 0:
                    errors.Add($"{prefix}.keys is required for a 'dedupe' step.");
                    break;
                case "aggregate" when aggregations is null || aggregations.Count == 0:
                    errors.Add($"{prefix}.aggregations is required for an 'aggregate' step.");
                    break;
            }

            steps.Add(new StepDefinition(
                type.ToLowerInvariant(), where, set, remove, rename, by, desc,
                count, offset, keys, groupBy, aggregations));
        }

        return steps;
    }

    private static List<AggregationDefinition>? ParseAggregations(JsonElement element, List<string> errors, string prefix)
    {
        if (!element.TryGetProperty("aggregations", out var raw) || raw.ValueKind == JsonValueKind.Null)
            return null;
        if (raw.ValueKind != JsonValueKind.Array)
        {
            errors.Add($"{prefix}.aggregations must be an array.");
            return null;
        }

        var result = new List<AggregationDefinition>();
        var index = 0;
        foreach (var item in raw.EnumerateArray())
        {
            index++;
            var itemPrefix = $"{prefix}.aggregations[{index}]";
            if (item.ValueKind != JsonValueKind.Object)
            {
                errors.Add($"{itemPrefix} must be an object.");
                continue;
            }
            var function = RequiredString(item, "function", errors, itemPrefix);
            var field = item.TryGetProperty("field", out var f) && f.ValueKind == JsonValueKind.String
                ? f.GetString() : null;
            var asName = RequiredString(item, "as", errors, itemPrefix);
            if (function is not null && !AggregateFunctions.Contains(function))
                errors.Add($"{itemPrefix}.function '{function}' is not supported (count, sum, avg, min, max).");
            if (function is not null && !string.Equals(function, "count", StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrWhiteSpace(field))
                errors.Add($"{itemPrefix}.field is required for a '{function}' aggregation.");
            if (function is not null && asName is not null)
                result.Add(new AggregationDefinition(function.ToLowerInvariant(), field ?? "", asName));
        }
        return result;
    }

    private static SinkDefinition? ParseSink(JsonElement root, List<string> errors)
    {
        if (!root.TryGetProperty("sink", out var sink) || sink.ValueKind != JsonValueKind.Object)
        {
            errors.Add("Missing object 'sink'.");
            return null;
        }

        var type = RequiredString(sink, "type", errors, "sink");
        if (type is not null && !SinkTypes.Contains(type))
            errors.Add($"sink.type '{type}' is not supported (csv, jsonl, console, null).");
        var path = OptionalString(sink, "path");
        if ((type == "csv" || type == "jsonl") && string.IsNullOrWhiteSpace(path))
            errors.Add($"sink.path is required for a '{type}' sink.");

        return new SinkDefinition(type ?? "", path);
    }

    private static string? RequiredString(JsonElement element, string property, List<string> errors, string prefix = "")
    {
        var value = OptionalString(element, property);
        if (string.IsNullOrWhiteSpace(value))
            errors.Add(string.IsNullOrEmpty(prefix) ? $"Missing string '{property}'." : $"{prefix}.{property} is required.");
        return value;
    }

    private static string? OptionalString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool? OptionalBool(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : null;

    private static int? OptionalInt(JsonElement element, string property, List<string> errors, string prefix)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number))
        {
            errors.Add($"{prefix}.{property} must be an integer.");
            return null;
        }
        return number;
    }

    private static Dictionary<string, string>? OptionalStringMap(JsonElement element, string property, List<string> errors, string prefix)
    {
        if (!element.TryGetProperty(property, out var raw) || raw.ValueKind == JsonValueKind.Null)
            return null;
        if (raw.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"{prefix}.{property} must be an object of string values.");
            return null;
        }
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in raw.EnumerateObject())
        {
            if (item.Value.ValueKind != JsonValueKind.String)
            {
                errors.Add($"{prefix}.{property}.{item.Name} must be a string.");
                continue;
            }
            map[item.Name] = item.Value.GetString()!;
        }
        return map;
    }

    private static IReadOnlyList<string>? OptionalStringArray(JsonElement element, string property, List<string> errors, string prefix)
    {
        if (!element.TryGetProperty(property, out var raw) || raw.ValueKind == JsonValueKind.Null)
            return null;
        if (raw.ValueKind != JsonValueKind.Array)
        {
            errors.Add($"{prefix}.{property} must be an array of strings.");
            return null;
        }
        var list = new List<string>();
        foreach (var item in raw.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                errors.Add($"{prefix}.{property} must contain only strings.");
                continue;
            }
            list.Add(item.GetString()!);
        }
        return list;
    }
}

/// <summary>Raised for any pipeline definition or execution problem, with a human-readable message.</summary>
public sealed class PipelineException : Exception
{
    public PipelineException(string message) : base(message) { }
}
