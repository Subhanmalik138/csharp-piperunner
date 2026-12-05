namespace PipeRunner.Sources;

/// <summary>HTTP JSON source (json-array or jsonl body). Implemented in stage 4.</summary>
public sealed class HttpSource : ISource
{
    public HttpSource(string url, string format) { }

    public IEnumerable<Row> Read() =>
        throw new PipelineException("HTTP source is not implemented yet.");
}
