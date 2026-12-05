using System.Net;
using System.Text;
using PipeRunner.Sources;

namespace PipeRunner.Tests;

public sealed class EndToEndTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"piperunner-e2e-{Guid.NewGuid():N}");

    public EndToEndTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
        try
        {
            var journal = Path.Combine(Directory.GetCurrentDirectory(), ".piperunner");
            if (Directory.Exists(journal))
                Directory.Delete(journal, recursive: true);
        }
        catch (IOException) { }
    }

    [Fact]
    public void FullPipeline_RunsCsvToJsonl()
    {
        File.WriteAllText(Path.Combine(_dir, "in.csv"), "region,amount\nnorth,10\nsouth,20\nnorth,30\n");
        File.WriteAllText(Path.Combine(_dir, "pipeline.json"), """
            {
              "name": "totals",
              "source": { "type": "csv", "path": "in.csv" },
              "steps": [
                { "type": "aggregate", "groupBy": ["region"],
                  "aggregations": [{ "function": "sum", "field": "amount", "as": "total" }] },
                { "type": "sort", "by": "total", "desc": true }
              ],
              "sink": { "type": "jsonl", "path": "out.jsonl" }
            }
            """);

        var exit = Runner.Run(Path.Combine(_dir, "pipeline.json"), dryRun: false);
        Assert.Equal(0, exit);

        var lines = File.ReadAllLines(Path.Combine(_dir, "out.jsonl"));
        Assert.Equal(2, lines.Length);
        Assert.Contains("\"region\":\"north\"", lines[0]);
        Assert.Contains("\"total\":40", lines[0]);
        Assert.Contains("\"region\":\"south\"", lines[1]);
    }

    [Fact]
    public void DryRun_DoesNotWriteSink()
    {
        File.WriteAllText(Path.Combine(_dir, "in.csv"), "a\n1\n2\n");
        File.WriteAllText(Path.Combine(_dir, "pipeline.json"), """
            { "name": "dry", "source": { "type": "csv", "path": "in.csv" },
              "sink": { "type": "csv", "path": "out.csv" } }
            """);

        var exit = Runner.Run(Path.Combine(_dir, "pipeline.json"), dryRun: true);
        Assert.Equal(0, exit);
        Assert.False(File.Exists(Path.Combine(_dir, "out.csv")));
    }

    [Fact]
    public void FailedRun_ReturnsOneAndRecordsJournal()
    {
        File.WriteAllText(Path.Combine(_dir, "pipeline.json"), """
            { "name": "broken", "source": { "type": "csv", "path": "missing.csv" },
              "sink": { "type": "null" } }
            """);

        var exit = Runner.Run(Path.Combine(_dir, "pipeline.json"), dryRun: false);
        Assert.Equal(1, exit);

        var journal = Path.Combine(Directory.GetCurrentDirectory(), ".piperunner", "runs.jsonl");
        Assert.True(File.Exists(journal));
        Assert.Contains("\"Status\":\"failed\"", File.ReadAllText(journal));
    }

    [Fact]
    public void HttpSource_ReadsJsonArrayFromLocalServer()
    {
        var body = "[{\"city\": \"Lahore\", \"temp\": 24}, {\"city\": \"Karachi\", \"temp\": 29}]";
        var client = new HttpClient(new FakeHandler(body));
        var source = new HttpSource("http://example.test/data", "json-array", client);
        var rows = source.Read().ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal("Lahore", rows[0]["city"]);
        Assert.Equal(24L, rows[0]["temp"]);
    }

    [Fact]
    public void HttpSource_ReadsJsonlBody()
    {
        var body = "{\"a\": 1}\n{\"a\": 2}\n";
        var client = new HttpClient(new FakeHandler(body));
        var source = new HttpSource("http://example.test/data", "jsonl", client);
        var rows = source.Read().ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal(2L, rows[1]["a"]);
    }

    /// <summary>In-memory HTTP handler: answers every request with a canned body, no sockets.</summary>
    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly string _body;

        public FakeHandler(string body) => _body = body;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_body, Encoding.UTF8, "application/json"),
            };
            return Task.FromResult(response);
        }
    }
}
