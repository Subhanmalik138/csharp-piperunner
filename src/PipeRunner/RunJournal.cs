using System.Text.Json;

namespace PipeRunner;

/// <summary>One recorded pipeline run, stored as a JSONL line.</summary>
public sealed record RunEntry(
    string Timestamp,
    string Pipeline,
    string Status,
    long RowsIn,
    long RowsOut,
    long DurationMs,
    string? Error);

/// <summary>
/// Append-only run journal at <c>.piperunner/runs.jsonl</c> in the working
/// directory. A failed run is recorded too, so a pipeline's history shows
/// what broke and when.
/// </summary>
public static class RunJournal
{
    public static string JournalPath =>
        Path.Combine(Directory.GetCurrentDirectory(), ".piperunner", "runs.jsonl");

    public static void Record(RunEntry entry)
    {
        var path = JournalPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.AppendAllText(path, JsonSerializer.Serialize(entry) + "\n");
    }

    public static int List(int limit)
    {
        var path = JournalPath;
        if (!File.Exists(path))
        {
            Console.WriteLine("No runs recorded yet.");
            return 0;
        }

        var entries = File.ReadLines(path)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(Parse)
            .Where(entry => entry is not null)
            .Select(entry => entry!)
            .Reverse()
            .Take(limit)
            .ToList();

        if (entries.Count == 0)
        {
            Console.WriteLine("No runs recorded yet.");
            return 0;
        }

        Console.WriteLine($"{"Time",-25} {"Pipeline",-24} {"Status",-7} {"In",6} {"Out",6} {"ms",7}");
        foreach (var entry in entries)
        {
            var time = DateTimeOffset.TryParse(entry.Timestamp, out var parsed)
                ? parsed.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss")
                : entry.Timestamp;
            Console.WriteLine($"{time,-25} {Truncate(entry.Pipeline, 24),-24} {entry.Status,-7} " +
                              $"{entry.RowsIn,6} {entry.RowsOut,6} {entry.DurationMs,7}" +
                              (entry.Error is not null ? $"  {entry.Error}" : ""));
        }
        return 0;
    }

    private static RunEntry? Parse(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<RunEntry>(line);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..(max - 1)] + "…";
}
