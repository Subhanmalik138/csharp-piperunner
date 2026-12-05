using System.Text.Json;

namespace PipeRunner.Sources;

/// <summary>
/// Streaming JSON Lines reader: one JSON object per line. Numbers become
/// long/double, nested objects and arrays are kept as their raw JSON text so
/// downstream steps still see a usable string value.
/// </summary>
public sealed class JsonlSource : ISource
{
    private readonly Func<TextReader> _openReader;

    public JsonlSource(string path)
        : this(() => new StreamReader(path)) { }

    public JsonlSource(TextReader reader)
        : this(() => reader) { }

    private JsonlSource(Func<TextReader> openReader) => _openReader = openReader;

    public IEnumerable<Row> Read()
    {
        using var reader = _openReader();
        string? line;
        var lineNumber = 0;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
                continue;
            yield return ParseLine(line, lineNumber);
        }
    }

    private static Row ParseLine(string line, int lineNumber)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(line);
        }
        catch (JsonException ex)
        {
            throw new PipelineException($"JSONL line {lineNumber}: {ex.Message}");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new PipelineException($"JSONL line {lineNumber}: each line must be a JSON object.");
            var row = new Row();
            foreach (var property in document.RootElement.EnumerateObject())
                row[property.Name] = ConvertValue(property.Value);
            return row;
        }
    }

    internal static object? ConvertValue(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => element.TryGetInt64(out var integer) ? (object)integer : element.GetDouble(),
        JsonValueKind.Object or JsonValueKind.Array => element.GetRawText(),
        _ => element.GetRawText(),
    };
}
