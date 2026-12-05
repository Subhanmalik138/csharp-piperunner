namespace PipeRunner.Sources;

/// <summary>Builds the right source for a pipeline's source definition.</summary>
public static class SourceFactory
{
    /// <summary>
    /// Relative source paths resolve against <paramref name="baseDirectory"/>
    /// (the directory containing the pipeline file).
    /// </summary>
    public static ISource Create(SourceDefinition definition, string baseDirectory)
    {
        var path = definition.Path is not null
            ? Resolve(definition.Path, baseDirectory)
            : null;

        return definition.Type.ToLowerInvariant() switch
        {
            "csv" => new CsvSource(path!, definition.Delimiter.Length == 1 ? definition.Delimiter[0] : ','),
            "jsonl" => new JsonlSource(path!),
            "http" => new HttpSource(definition.Url!, definition.Format),
            _ => throw new PipelineException($"Unsupported source type '{definition.Type}'."),
        };
    }

    public static string Resolve(string path, string baseDirectory) =>
        Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(baseDirectory, path));
}
