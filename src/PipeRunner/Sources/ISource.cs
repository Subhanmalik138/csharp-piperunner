namespace PipeRunner.Sources;

/// <summary>A row source: streams rows lazily so large files never load fully into memory.</summary>
public interface ISource
{
    IEnumerable<Row> Read();
}
