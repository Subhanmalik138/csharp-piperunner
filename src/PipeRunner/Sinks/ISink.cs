namespace PipeRunner.Sinks;

/// <summary>A row sink: consumes the pipeline output. Returns rows written.</summary>
public interface ISink
{
    long Write(IEnumerable<Row> rows);
}
