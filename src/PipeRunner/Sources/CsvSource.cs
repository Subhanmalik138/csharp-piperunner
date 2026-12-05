using System.Text;

namespace PipeRunner.Sources;

/// <summary>
/// Streaming RFC 4180-style CSV reader: quoted fields, doubled-quote escapes,
/// configurable delimiter, header row, per-cell type inference. Reads lazily
/// from a <see cref="TextReader"/> so callers can stream files or strings.
/// </summary>
public sealed class CsvSource : ISource
{
    private readonly Func<TextReader> _openReader;
    private readonly char _delimiter;

    public CsvSource(string path, char delimiter = ',')
        : this(() => new StreamReader(path), delimiter) { }

    public CsvSource(TextReader reader, char delimiter = ',')
        : this(() => reader, delimiter) { }

    private CsvSource(Func<TextReader> openReader, char delimiter)
    {
        _openReader = openReader;
        _delimiter = delimiter;
    }

    public IEnumerable<Row> Read()
    {
        using var reader = _openReader();
        var parser = new CsvParser(reader, _delimiter);
        var header = parser.ReadRecord();
        if (header is null)
            yield break;

        var columns = DedupeHeaders(header);
        List<string?>? record;
        while ((record = parser.ReadRecord()) is not null)
        {
            if (record.Count == 1 && string.IsNullOrEmpty(record[0]))
                continue; // blank line
            var row = new Row();
            for (var i = 0; i < columns.Count; i++)
            {
                var cell = i < record.Count ? record[i] : null;
                row[columns[i]] = Values.Coerce(cell);
            }
            yield return row;
        }
    }

    private static List<string> DedupeHeaders(List<string?> header)
    {
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var columns = new List<string>();
        foreach (var raw in header)
        {
            var name = string.IsNullOrWhiteSpace(raw) ? "column" : raw.Trim();
            if (seen.TryGetValue(name, out var count))
            {
                count++;
                seen[name] = count;
                name = $"{name}_{count}";
            }
            else
            {
                seen[name] = 1;
            }
            columns.Add(name);
        }
        return columns;
    }

    /// <summary>Minimal CSV record parser: one record per call, null at end of input.</summary>
    internal sealed class CsvParser
    {
        private readonly TextReader _reader;
        private readonly char _delimiter;

        public CsvParser(TextReader reader, char delimiter)
        {
            _reader = reader;
            _delimiter = delimiter;
        }

        public List<string?>? ReadRecord()
        {
            var fields = new List<string?>();
            var field = new StringBuilder();
            var inQuotes = false;
            var fieldStarted = false;
            var anyChar = false;

            while (true)
            {
                var next = _reader.Read();
                if (next == -1)
                {
                    if (!anyChar && fields.Count == 0)
                        return null;
                    fields.Add(field.ToString());
                    return fields;
                }

                anyChar = true;
                var ch = (char)next;

                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (_reader.Peek() == '"')
                        {
                            _reader.Read();
                            field.Append('"');
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(ch);
                    }
                    continue;
                }

                if (ch == '"' && !fieldStarted && field.Length == 0)
                {
                    inQuotes = true;
                    fieldStarted = true;
                    continue;
                }

                if (ch == _delimiter)
                {
                    fields.Add(field.ToString());
                    field.Clear();
                    fieldStarted = false;
                    continue;
                }

                if (ch == '\r')
                {
                    if (_reader.Peek() == '\n')
                        _reader.Read();
                    fields.Add(field.ToString());
                    return fields;
                }

                if (ch == '\n')
                {
                    fields.Add(field.ToString());
                    return fields;
                }

                field.Append(ch);
                fieldStarted = true;
            }
        }
    }
}
