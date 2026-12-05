namespace PipeRunner;

/// <summary>A parsed pipeline definition: one source, an ordered list of transform steps, one sink.</summary>
public sealed record PipelineDefinition(
    string Name,
    SourceDefinition Source,
    IReadOnlyList<StepDefinition> Steps,
    SinkDefinition Sink);

public sealed record SourceDefinition(
    string Type,
    string? Path,
    string? Url,
    string Delimiter,
    string Format);

public sealed record SinkDefinition(
    string Type,
    string? Path);

/// <summary>
/// One transform step. Only the fields a step type needs are populated;
/// <see cref="PipelineLoader"/> validates that per type.
/// </summary>
public sealed record StepDefinition(
    string Type,
    string? Where,
    Dictionary<string, string>? Set,
    IReadOnlyList<string>? Remove,
    Dictionary<string, string>? Rename,
    string? By,
    bool Desc,
    int? Count,
    int? Offset,
    IReadOnlyList<string>? Keys,
    IReadOnlyList<string>? GroupBy,
    IReadOnlyList<AggregationDefinition>? Aggregations);

public sealed record AggregationDefinition(string Function, string Field, string As);
