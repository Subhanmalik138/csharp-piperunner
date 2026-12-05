namespace PipeRunner.Expressions;

/// <summary>An expression evaluated against one row. All nodes are immutable.</summary>
public abstract record Expr
{
    public abstract object? Eval(Row row);
}

/// <summary>A literal: number, string, bool or null.</summary>
public sealed record LiteralExpr(object? Value) : Expr
{
    public override object? Eval(Row row) => Value;
}

/// <summary>A field reference: the row's value for this column, or null if absent.</summary>
public sealed record FieldExpr(string Name) : Expr
{
    public override object? Eval(Row row) => row.Has(Name) ? row[Name] : null;
}

/// <summary>Unary operator: ! (logical not) or - (numeric negation).</summary>
public sealed record UnaryExpr(string Op, Expr Operand) : Expr
{
    public override object? Eval(Row row)
    {
        var value = Operand.Eval(row);
        return Op switch
        {
            "!" => !Values.Truthy(value),
            "-" => Values.ToNumber(value) is { } number ? -number : null,
            _ => throw new PipelineException($"Unknown unary operator '{Op}'."),
        };
    }
}

/// <summary>Binary operator: arithmetic, comparison or logical.</summary>
public sealed record BinaryExpr(string Op, Expr Left, Expr Right) : Expr
{
    public override object? Eval(Row row)
    {
        // Logical operators short-circuit and never touch the right side unnecessarily.
        if (Op == "&&")
            return Values.Truthy(Left.Eval(row)) && Values.Truthy(Right.Eval(row));
        if (Op == "||")
            return Values.Truthy(Left.Eval(row)) || Values.Truthy(Right.Eval(row));

        var left = Left.Eval(row);
        var right = Right.Eval(row);

        return Op switch
        {
            "+" => Add(left, right),
            "-" => Arithmetic(left, right, (a, b) => a - b),
            "*" => Arithmetic(left, right, (a, b) => a * b),
            "/" => Divide(left, right, (a, b) => a / b),
            "%" => Divide(left, right, (a, b) => a % b),
            "==" => Values.Equal(left, right),
            "!=" => !Values.Equal(left, right),
            "<" => Relational(left, right) is { } r1 && r1 < 0,
            "<=" => Relational(left, right) is { } r2 && r2 <= 0,
            ">" => Relational(left, right) is { } r3 && r3 > 0,
            ">=" => Relational(left, right) is { } r4 && r4 >= 0,
            _ => throw new PipelineException($"Unknown binary operator '{Op}'."),
        };
    }

    private static object? Add(object? left, object? right)
    {
        if (left is string || right is string)
            return Values.ToText(left) + Values.ToText(right);
        return Arithmetic(left, right, (a, b) => a + b);
    }

    private static object? Divide(object? left, object? right, Func<double, double, double> op)
    {
        // Division/modulo by zero (or by a missing value) is null, not Infinity/NaN.
        if (Values.ToNumber(right) is null or 0)
            return null;
        return Arithmetic(left, right, op);
    }

    private static object? Arithmetic(object? left, object? right, Func<double, double, double> op)
    {
        var a = Values.ToNumber(left);
        var b = Values.ToNumber(right);
        if (a is null || b is null)
            return null;
        var result = op(a.Value, b.Value);
        // Keep integers integral when both inputs were integral and the result is whole.
        if (left is long && right is long && result == Math.Truncate(result)
            && result >= long.MinValue && result <= long.MaxValue)
            return (long)result;
        return result;
    }

    /// <summary>Null never orders against a value: returns null so the comparison is false.</summary>
    private static int? Relational(object? left, object? right)
    {
        if (left is null || right is null)
            return null;
        return Values.Compare(left, right);
    }
}

/// <summary>A built-in function call.</summary>
public sealed record CallExpr(string Name, IReadOnlyList<Expr> Args) : Expr
{
    public override object? Eval(Row row)
    {
        var args = Args.Select(a => a.Eval(row)).ToArray();
        return Functions.Call(Name, args);
    }
}
