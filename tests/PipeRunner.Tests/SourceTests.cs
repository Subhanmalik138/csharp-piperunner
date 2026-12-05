using PipeRunner.Sources;

namespace PipeRunner.Tests;

public sealed class SourceTests
{
    private static List<Row> ReadCsv(string text, char delimiter = ',') =>
        new CsvSource(new StringReader(text), delimiter).Read().ToList();

    private static List<Row> ReadJsonl(string text) =>
        new JsonlSource(new StringReader(text)).Read().ToList();

    [Fact]
    public void Csv_BasicRowsWithTypeInference()
    {
        var rows = ReadCsv("name,age,score\nAda,36,9.5\nBob,41,7\n");
        Assert.Equal(2, rows.Count);
        Assert.Equal("Ada", rows[0]["name"]);
        Assert.Equal(36L, rows[0]["age"]);
        Assert.Equal(9.5, rows[0]["score"]);
        Assert.Equal(7L, rows[1]["score"]);
    }

    [Fact]
    public void Csv_QuotedFieldsWithCommasAndEscapedQuotes()
    {
        var rows = ReadCsv("id,note\n1,\"hello, \"\"world\"\"\"\n2,plain\n");
        Assert.Equal("hello, \"world\"", rows[0]["note"]);
        Assert.Equal("plain", rows[1]["note"]);
    }

    [Fact]
    public void Csv_QuotedFieldMaySpanLines()
    {
        var rows = ReadCsv("id,note\n1,\"line one\nline two\"\n");
        Assert.Equal("line one\nline two", rows[0]["note"]);
    }

    [Fact]
    public void Csv_CustomDelimiter()
    {
        var rows = ReadCsv("a;b\n1;2\n", ';');
        Assert.Equal(1L, rows[0]["a"]);
        Assert.Equal(2L, rows[0]["b"]);
    }

    [Fact]
    public void Csv_BlankLinesAreSkipped()
    {
        var rows = ReadCsv("a\n1\n\n2\n");
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public void Csv_EmptyCellsBecomeNull()
    {
        var rows = ReadCsv("a,b\n1,\n");
        Assert.Null(rows[0]["b"]);
    }

    [Fact]
    public void Csv_DuplicateHeadersAreSuffixed()
    {
        var rows = ReadCsv("a,a\n1,2\n");
        Assert.Equal(1L, rows[0]["a"]);
        Assert.Equal(2L, rows[0]["a_2"]);
    }

    [Fact]
    public void Csv_EmptyInputYieldsNoRows()
    {
        Assert.Empty(ReadCsv(""));
    }

    [Fact]
    public void Csv_ShortRowsPadWithNull()
    {
        var rows = ReadCsv("a,b,c\n1,2\n");
        Assert.Equal(1L, rows[0]["a"]);
        Assert.Null(rows[0]["c"]);
    }

    [Fact]
    public void Jsonl_BasicRows()
    {
        var rows = ReadJsonl("{\"name\": \"Ada\", \"age\": 36, \"admin\": true}\n{\"name\": \"Bob\", \"age\": 41}\n");
        Assert.Equal(2, rows.Count);
        Assert.Equal("Ada", rows[0]["name"]);
        Assert.Equal(36L, rows[0]["age"]);
        Assert.Equal(true, rows[0]["admin"]);
        Assert.Null(rows[1]["admin"]);
    }

    [Fact]
    public void Jsonl_NestedValuesBecomeRawJson()
    {
        var rows = ReadJsonl("{\"tags\": [\"a\", \"b\"], \"meta\": {\"x\": 1}}\n");
        Assert.Equal("[\"a\", \"b\"]", rows[0]["tags"]);
        Assert.Equal("{\"x\": 1}", rows[0]["meta"]);
    }

    [Fact]
    public void Jsonl_BlankLinesAreSkipped()
    {
        var rows = ReadJsonl("\n{\"a\": 1}\n\n{\"a\": 2}\n");
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public void Jsonl_NonObjectLineThrows()
    {
        Assert.Throws<PipelineException>(() => ReadJsonl("[1, 2]\n"));
    }

    [Fact]
    public void Jsonl_InvalidJsonThrows()
    {
        Assert.Throws<PipelineException>(() => ReadJsonl("{not json}\n"));
    }
}
