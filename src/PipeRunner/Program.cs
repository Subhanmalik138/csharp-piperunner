namespace PipeRunner;

/// <summary>PipeRunner CLI: validate, describe, run and runs.</summary>
public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 2;
        }

        try
        {
            return args[0].ToLowerInvariant() switch
            {
                "validate" => Validate(RequirePath(args, "validate")),
                "describe" => Describe(RequirePath(args, "describe")),
                "run" => Runner.Run(RequirePath(args, "run"), args.Contains("--dry-run")),
                "runs" => RunJournal.List(Limit(args)),
                "--help" or "-h" or "help" => Usage(),
                _ => Unknown(args[0]),
            };
        }
        catch (PipelineException ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
        catch (FileNotFoundException ex)
        {
            Console.Error.WriteLine($"Error: file not found: {ex.FileName}");
            return 1;
        }
    }

    private static string RequirePath(string[] args, string command)
    {
        if (args.Length < 2)
            throw new PipelineException($"Usage: piperunner {command} <pipeline.json>");
        return args[1];
    }

    private static int Limit(string[] args)
    {
        for (var i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "--limit" && int.TryParse(args[i + 1], out var limit) && limit > 0)
                return limit;
        }
        return 10;
    }

    private static int Validate(string path)
    {
        var pipeline = PipelineLoader.Load(path);
        Console.WriteLine($"OK: '{pipeline.Name}' is valid ({pipeline.Steps.Count} step(s), " +
                          $"source={pipeline.Source.Type}, sink={pipeline.Sink.Type}).");
        return 0;
    }

    private static int Describe(string path)
    {
        var pipeline = PipelineLoader.Load(path);
        Console.WriteLine($"Pipeline: {pipeline.Name}");
        Console.WriteLine($"  Source: {pipeline.Source.Type}" +
                          (pipeline.Source.Path is not null ? $" {pipeline.Source.Path}" : "") +
                          (pipeline.Source.Url is not null ? $" {pipeline.Source.Url}" : ""));
        foreach (var step in pipeline.Steps)
            Console.WriteLine($"  Step:   {DescribeStep(step)}");
        Console.WriteLine($"  Sink:   {pipeline.Sink.Type}" +
                          (pipeline.Sink.Path is not null ? $" {pipeline.Sink.Path}" : ""));
        return 0;
    }

    private static string DescribeStep(StepDefinition step) => step.Type switch
    {
        "filter" => $"filter where {step.Where}",
        "map" => "map " + string.Join(", ", (step.Set ?? new Dictionary<string, string>()).Select(kv => $"{kv.Key} = {kv.Value}")) +
                 (step.Remove is { Count: > 0 } ? $" (remove {string.Join(", ", step.Remove)})" : ""),
        "rename" => "rename " + string.Join(", ", (step.Rename ?? new Dictionary<string, string>()).Select(kv => $"{kv.Key} -> {kv.Value}")),
        "sort" => $"sort by {step.By}" + (step.Desc ? " desc" : ""),
        "limit" => $"limit {step.Count}" + (step.Offset is > 0 ? $" offset {step.Offset}" : ""),
        "dedupe" => $"dedupe on {string.Join(", ", step.Keys ?? Array.Empty<string>())}",
        "aggregate" => "aggregate" +
                       (step.GroupBy is { Count: > 0 } ? $" group by {string.Join(", ", step.GroupBy)}" : "") +
                       $" -> {string.Join(", ", (step.Aggregations ?? new List<AggregationDefinition>()).Select(a => $"{a.Function}({a.Field}) as {a.As}"))}",
        _ => step.Type,
    };

    private static int Unknown(string command)
    {
        Console.Error.WriteLine($"Unknown command: {command}");
        PrintUsage();
        return 2;
    }

    private static int Usage()
    {
        PrintUsage();
        return 0;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("PipeRunner - declarative ETL pipeline runner");
        Console.WriteLine();
        Console.WriteLine("Usage:");
        Console.WriteLine("  piperunner validate <pipeline.json>   Validate a pipeline definition");
        Console.WriteLine("  piperunner describe <pipeline.json>   Show the pipeline's stages");
        Console.WriteLine("  piperunner run <pipeline.json> [--dry-run]");
        Console.WriteLine("                                        Execute a pipeline");
        Console.WriteLine("  piperunner runs [--limit N]           List recent runs");
    }
}
