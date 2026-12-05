namespace PipeRunner;

/// <summary>Reads the run journal. (Implemented in stage 4.)</summary>
public static class RunJournal
{
    public static int List(int limit) =>
        throw new PipelineException("No runs recorded yet.");
}
