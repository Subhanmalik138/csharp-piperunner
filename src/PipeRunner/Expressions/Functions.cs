namespace PipeRunner.Expressions;

/// <summary>Built-in functions available in filter and map expressions.</summary>
public static class Functions
{
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "upper", "lower", "trim", "len", "abs", "round",
        "coalesce", "contains", "startsWith", "endsWith",
    };

    public static bool Exists(string name) => Names.Contains(name);

    public static object? Call(string name, object?[] args) => name.ToLowerInvariant() switch
    {
        "upper" => Values.ToText(Arg(args, 0)).ToUpperInvariant(),
        "lower" => Values.ToText(Arg(args, 0)).ToLowerInvariant(),
        "trim" => Values.ToText(Arg(args, 0)).Trim(),
        "len" => Arg(args, 0) switch
        {
            null => 0L,
            string s => (long)s.Length,
            _ => 0L,
        },
        "abs" => Values.ToNumber(Arg(args, 0)) is { } n ? Math.Abs(n) : null,
        "round" => Values.ToNumber(Arg(args, 0)) is { } n ? (long)Math.Round(n) : null,
        "coalesce" => args.FirstOrDefault(a => a is not null),
        "contains" => Values.ToText(Arg(args, 0)).Contains(Values.ToText(Arg(args, 1)), StringComparison.Ordinal),
        "startswith" => Values.ToText(Arg(args, 0)).StartsWith(Values.ToText(Arg(args, 1)), StringComparison.Ordinal),
        "endswith" => Values.ToText(Arg(args, 0)).EndsWith(Values.ToText(Arg(args, 1)), StringComparison.Ordinal),
        _ => throw new PipelineException($"Unknown function '{name}'."),
    };

    private static object? Arg(object?[] args, int index) =>
        index < args.Length ? args[index] : null;
}
