namespace PipeRunner.Transforms;

/// <summary>
/// One pipeline step. Streaming steps yield rows lazily; blocking steps
/// (sort, aggregate) materialize their input before yielding.
/// </summary>
public interface ITransform
{
    IEnumerable<Row> Apply(IEnumerable<Row> input);
}
