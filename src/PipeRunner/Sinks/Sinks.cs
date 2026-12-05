using System.Text;
using System.Text.Json;

namespace PipeRunner.Sinks;

/// <summary>Writes rows as CSV: header from the first row's columns, RFC 4180 escaping.</summary>
public sealed class CsvSink : ISink
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly Func<TextWriter> _openWriter;
    private readonly char _delimiter;

    public CsvSink(string path, char delimiter = ',')
        : this(() => new StreamWriter(path, append: false, Utf8NoBom), delimiter) { }

    public CsvSink(TextWriter writer, char delimiter = ',')
        : this(() => writer, delimiter) { }

    private CsvSink(Func<TextWriter> openWriter, char delimiter)
    {
        _openWriter = openWriter;
        _delimiter = delimiter;
    }

    public long Write(IEnumerable<Row> rows)
    {
        using var writer = _openWriter();
        long count = 0;
        List<string>? columns = null;
        foreach (var row in rows)
        {
            columns ??= row.Columns.ToList();
            if (count == 0)
                writer.WriteLine(string.Join(_delimiter, columns.Select(Escape)));
            writer.WriteLine(string.Join(_delimiter, columns.Select(c => Escape(Values.ToText(row[c])))));
            count++;
        }
        return count;
    }

    private string Escape(string value)
    {
        if (value.Contains(_delimiter) || value.Contains('"') || value.Contains('\r') || value.Contains('\n'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }
}

/// <summary>Writes one JSON object per row.</summary>
public sealed class JsonlSink : ISink
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly Func<TextWriter> _openWriter;

    public JsonlSink(string path)
        : this(() => new StreamWriter(path, append: false, Utf8NoBom)) { }

    public JsonlSink(TextWriter writer)
        : this(() => writer) { }

    private JsonlSink(Func<TextWriter> openWriter) => _openWriter = openWriter;

    public long Write(IEnumerable<Row> rows)
    {
        using var writer = _openWriter();
        long count = 0;
        foreach (var row in rows)
        {
            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var column in row.Columns)
                values[column] = row[column];
            writer.WriteLine(JsonSerializer.Serialize(values));
            count++;
        }
        return count;
    }
}

/// <summary>Prints an aligned table to a text writer (console by default).</summary>
public sealed class ConsoleSink : ISink
{
    private readonly TextWriter _writer;
    private readonly int _maxRows;

    public ConsoleSink(TextWriter? writer = null, int maxRows = 100)
    {
        _writer = writer ?? Console.Out;
        _maxRows = maxRows;
    }

    public long Write(IEnumerable<Row> rows)
    {
        // Print at most _maxRows but still count the whole stream.
        var shown = new List<Row>();
        long total = 0;
        foreach (var row in rows)
        {
            total++;
            if (shown.Count < _maxRows)
                shown.Add(row);
        }

        if (shown.Count == 0)
        {
            _writer.WriteLine("(no rows)");
            return 0;
        }

        var columns = shown[0].Columns.ToList();
        var widths = columns.Select(c => c.Length).ToArray();
        var cells = new List<string[]>();
        foreach (var row in shown)
        {
            var rowCells = columns.Select(c => Values.ToText(row[c])).ToArray();
            for (var i = 0; i < rowCells.Length; i++)
                widths[i] = Math.Max(widths[i], rowCells[i].Length);
            cells.Add(rowCells);
        }

        string Format(string[] rowCells) =>
            "| " + string.Join(" | ", rowCells.Select((cell, i) => cell.PadRight(widths[i]))) + " |";

        _writer.WriteLine(Format(columns.ToArray()));
        _writer.WriteLine("|-" + string.Join("-|-", widths.Select(w => new string('-', w))) + "-|");
        foreach (var rowCells in cells)
            _writer.WriteLine(Format(rowCells));
        _writer.WriteLine(total > shown.Count
            ? $"({shown.Count} of {total} rows shown)"
            : $"({shown.Count} row(s))");
        return total;
    }
}

/// <summary>Discards rows, counting them. Useful for dry validation of a pipeline's output shape.</summary>
public sealed class NullSink : ISink
{
    public long Write(IEnumerable<Row> rows)
    {
        long count = 0;
        foreach (var _ in rows)
            count++;
        return count;
    }
}
