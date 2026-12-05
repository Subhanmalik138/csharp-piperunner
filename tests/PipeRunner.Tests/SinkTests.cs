using PipeRunner.Sinks;

namespace PipeRunner.Tests;

public sealed class SinkTests
{
    private static Row Make(params (string, object?)[] fields)
    {
        var row = new Row();
        foreach (var (name, value) in fields)
            row[name] = value;
        return row;
    }

    [Fact]
    public void CsvSink_RoundTripsSpecialCharacters()
    {
        var writer = new StringWriter();
        var sink = new CsvSink(writer);
        var rows = new[] { Make(("a", "hello, world"), ("b", "say \"hi\"")), Make(("a", "plain"), ("b", 5L)) };
        Assert.Equal(2, sink.Write(rows));
        var text = writer.ToString();
        Assert.Contains("\"hello, world\"", text);
        Assert.Contains("\"say \"\"hi\"\"\"", text);
        Assert.Contains("plain,5", text);
    }

    [Fact]
    public void CsvSink_WritesHeaderFromFirstRow()
    {
        var writer = new StringWriter();
        new CsvSink(writer).Write(new[] { Make(("x", 1L), ("y", 2L)) });
        Assert.StartsWith("x,y", writer.ToString());
    }

    [Fact]
    public void CsvSink_EmptyInputWritesNothing()
    {
        var writer = new StringWriter();
        Assert.Equal(0, new CsvSink(writer).Write(Array.Empty<Row>()));
        Assert.Equal("", writer.ToString());
    }

    [Fact]
    public void JsonlSink_WritesOneObjectPerRow()
    {
        var writer = new StringWriter();
        var rows = new[] { Make(("name", "Ada"), ("age", 36L)), Make(("name", "Bob"), ("age", null)) };
        Assert.Equal(2, new JsonlSink(writer).Write(rows));
        var lines = writer.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Contains("\"name\":\"Ada\"", lines[0]);
        Assert.Contains("\"age\":36", lines[0]);
        Assert.Contains("\"age\":null", lines[1]);
    }

    [Fact]
    public void NullSink_CountsRows()
    {
        Assert.Equal(3, new NullSink().Write(new[] { Make(("a", 1L)), Make(("a", 2L)), Make(("a", 3L)) }));
    }

    [Fact]
    public void ConsoleSink_PrintsAlignedTable()
    {
        var writer = new StringWriter();
        var count = new ConsoleSink(writer).Write(new[] { Make(("name", "Ada"), ("age", 36L)) });
        Assert.Equal(1, count);
        var text = writer.ToString();
        Assert.Contains("name", text);
        Assert.Contains("Ada", text);
        Assert.Contains("(1 row(s))", text);
    }
}
