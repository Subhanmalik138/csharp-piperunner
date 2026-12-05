using PipeRunner.Sources;

namespace PipeRunner.Sinks;

/// <summary>Builds the right sink for a pipeline's sink definition.</summary>
public static class SinkFactory
{
    /// <summary>Relative sink paths resolve against the pipeline file's directory.</summary>
    public static ISink Create(SinkDefinition definition, string baseDirectory) =>
        definition.Type.ToLowerInvariant() switch
        {
            "csv" => new CsvSink(SourceFactory.Resolve(definition.Path!, baseDirectory)),
            "jsonl" => new JsonlSink(SourceFactory.Resolve(definition.Path!, baseDirectory)),
            "console" => new ConsoleSink(),
            "null" => new NullSink(),
            _ => throw new PipelineException($"Unsupported sink type '{definition.Type}'."),
        };
}
