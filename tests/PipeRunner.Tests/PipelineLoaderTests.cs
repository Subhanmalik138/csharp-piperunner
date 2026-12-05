namespace PipeRunner.Tests;

public sealed class PipelineLoaderTests
{
    private static string WriteTemp(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), $"piperunner-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        return path;
    }

    private const string Valid = """
        {
          "name": "demo",
          "source": { "type": "csv", "path": "in.csv" },
          "steps": [
            { "type": "filter", "where": "amount > 10" },
            { "type": "aggregate", "groupBy": ["region"],
              "aggregations": [{ "function": "sum", "field": "amount", "as": "total" }] }
          ],
          "sink": { "type": "jsonl", "path": "out.jsonl" }
        }
        """;

    [Fact]
    public void LoadsValidPipeline()
    {
        var path = WriteTemp(Valid);
        try
        {
            var pipeline = PipelineLoader.Load(path);
            Assert.Equal("demo", pipeline.Name);
            Assert.Equal("csv", pipeline.Source.Type);
            Assert.Equal(2, pipeline.Steps.Count);
            Assert.Equal("jsonl", pipeline.Sink.Type);
            Assert.Equal("region", pipeline.Steps[1].GroupBy![0]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void MissingSourceIsReported()
    {
        var path = WriteTemp("""{ "name": "x", "sink": { "type": "null" } }""");
        try
        {
            var ex = Assert.Throws<PipelineException>(() => PipelineLoader.Load(path));
            Assert.Contains("source", ex.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UnknownStepTypeIsReported()
    {
        var path = WriteTemp("""
            { "name": "x",
              "source": { "type": "csv", "path": "in.csv" },
              "steps": [{ "type": "teleport" }],
              "sink": { "type": "null" } }
            """);
        try
        {
            var ex = Assert.Throws<PipelineException>(() => PipelineLoader.Load(path));
            Assert.Contains("teleport", ex.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FilterWithoutWhereIsReported()
    {
        var path = WriteTemp("""
            { "name": "x",
              "source": { "type": "csv", "path": "in.csv" },
              "steps": [{ "type": "filter" }],
              "sink": { "type": "null" } }
            """);
        try
        {
            var ex = Assert.Throws<PipelineException>(() => PipelineLoader.Load(path));
            Assert.Contains("where", ex.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void InvalidJsonIsReported()
    {
        var path = WriteTemp("{ not json");
        try
        {
            Assert.Throws<PipelineException>(() => PipelineLoader.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void HttpSourceRequiresUrl()
    {
        var path = WriteTemp("""
            { "name": "x",
              "source": { "type": "http" },
              "sink": { "type": "null" } }
            """);
        try
        {
            var ex = Assert.Throws<PipelineException>(() => PipelineLoader.Load(path));
            Assert.Contains("url", ex.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
