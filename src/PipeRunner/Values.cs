using System.Globalization;

namespace PipeRunner;

/// <summary>
/// Scalar value helpers. PipeRunner rows hold only null, string, long, double
/// or bool; everything else is coerced on the way in so sources, expressions
/// and sinks all agree on the same five types.
/// </summary>
public static class Values
{
    /// <summary>Infers the tightest scalar type for a raw text cell.</summary>
    public static object? Coerce(string? text)
    {
        if (text is null)
            return null;
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
            return null;
        if (bool.TryParse(trimmed, out var boolean))
            return boolean;
        if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
            return integer;
        if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var real))
            return real;
        return text;
    }

    public static bool IsNumber(object? value) => value is long or double;

    public static double? ToNumber(object? value) => value switch
    {
        null => null,
        long l => l,
        double d => d,
        bool => null,
        string s when double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) => n,
        _ => null,
    };

    public static string ToText(object? value) => value switch
    {
        null => "",
        string s => s,
        bool b => b ? "true" : "false",
        long l => l.ToString(CultureInfo.InvariantCulture),
        // G15 trims binary floating-point noise (210 * 1.1 prints as 231,
        // not 231.00000000000003) while keeping 15 significant digits.
        double d => d.ToString("G15", CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    public static bool Truthy(object? value) => value switch
    {
        null => false,
        bool b => b,
        long l => l != 0,
        double d => d != 0,
        string s => s.Length > 0,
        _ => true,
    };

    /// <summary>
    /// Total ordering across the scalar types: numbers compare numerically
    /// (long and double mix freely), everything else compares as text.
    /// Null sorts before any value.
    /// </summary>
    public static int Compare(object? left, object? right)
    {
        if (left is null && right is null) return 0;
        if (left is null) return -1;
        if (right is null) return 1;
        if (IsNumber(left) && IsNumber(right))
            return ToNumber(left)!.Value.CompareTo(ToNumber(right)!.Value);
        return string.CompareOrdinal(ToText(left), ToText(right));
    }

    public static bool Equal(object? left, object? right)
    {
        if (left is null || right is null) return left is null && right is null;
        if (IsNumber(left) && IsNumber(right))
            return ToNumber(left)!.Value.Equals(ToNumber(right)!.Value);
        return string.Equals(ToText(left), ToText(right), StringComparison.Ordinal);
    }
}
