namespace PipeRunner;

/// <summary>
/// One record flowing through a pipeline: an ordered set of named, typed values.
/// Field names are case-insensitive; column order follows first insertion so
/// sinks can reproduce a stable header.
/// </summary>
public sealed class Row
{
    private readonly Dictionary<string, object?> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _columns = new();

    public IReadOnlyList<string> Columns => _columns;

    public object? this[string name]
    {
        get => _values.TryGetValue(name, out var value) ? value : null;
        set
        {
            if (!_values.ContainsKey(name))
                _columns.Add(name);
            _values[name] = value;
        }
    }

    public bool Has(string name) => _values.ContainsKey(name);

    public bool Remove(string name)
    {
        if (!_values.Remove(name))
            return false;
        _columns.RemoveAll(c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase));
        return true;
    }

    public void Rename(string oldName, string newName)
    {
        if (!_values.TryGetValue(oldName, out var value) || string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase))
            return;
        var index = _columns.FindIndex(c => string.Equals(c, oldName, StringComparison.OrdinalIgnoreCase));
        _values.Remove(oldName);
        _columns[index] = newName;
        _values[newName] = value;
    }

    public Row Clone()
    {
        var copy = new Row();
        foreach (var column in _columns)
            copy[column] = _values[column];
        return copy;
    }

    public static Row From(Dictionary<string, object?> values)
    {
        var row = new Row();
        foreach (var (key, value) in values)
            row[key] = value;
        return row;
    }
}
