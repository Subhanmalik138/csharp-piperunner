using System.Diagnostics;
using System.Text.Json;
using PipeRunner.Sinks;
using PipeRunner.Sources;
using PipeRunner.Transforms;

namespace PipeRunner;

/// <summary>Executes a pipeline: source → steps → sink, and records the run.</summary>
public static class Runner
{
    public static int Run(string pipelinePath, bool dryRun)
    {
        var started = DateTimeOffset.UtcNow;
        var stopwatch = Stopwatch.StartNew();
        var pipelineName = Path.GetFileName(pipelinePath);
        long rowsIn = 0;
        long rowsOut = 0;
        string? error = null;

        try
        {
            var pipeline = PipelineLoader.Load(pipelinePath);
            pipelineName = pipeline.Name;
            var baseDirectory = Path.GetDirectoryName(Path.GetFullPath(pipelinePath))!;

            IEnumerable<Row> rows = SourceFactory.Create(pipeline.Source, baseDirectory).Read();
            rows = Counted(rows, () => rowsIn++);
            foreach (var step in pipeline.Steps)
                rows = TransformFactory.Build(step).Apply(rows);

            if (dryRun)
            {
                foreach (var _ in rows)
                    rowsOut++;
                Console.WriteLine($"Dry run: '{pipeline.Name}' would produce {rowsOut} row(s) from {rowsIn}.");
            }
            else
            {
                var sink = SinkFactory.Create(pipeline.Sink, baseDirectory);
                rowsOut = sink.Write(rows);
                Console.WriteLine($"Done: '{pipeline.Name}' — {rowsIn} row(s) in, {rowsOut} row(s) out " +
                                  $"in {stopwatch.ElapsedMilliseconds} ms.");
            }
        }
        catch (Exception ex) when (ex is PipelineException or IOException or JsonException
                                       or HttpRequestException or UnauthorizedAccessException)
        {
            error = ex.Message;
            Console.Error.WriteLine($"Error: {error}");
            return 1;
        }
        finally
        {
            stopwatch.Stop();
            RunJournal.Record(new RunEntry(
                started.ToString("o"),
                pipelineName,
                error is null ? "ok" : "failed",
                rowsIn,
                rowsOut,
                stopwatch.ElapsedMilliseconds,
                error));
        }

        return 0;
    }

    private static IEnumerable<Row> Counted(IEnumerable<Row> rows, Action onRow)
    {
        foreach (var row in rows)
        {
            onRow();
            yield return row;
        }
    }
}
