using PipeRunner.Expressions;

namespace PipeRunner.Tests;

public sealed class ExpressionTests
{
    private static Row RowWith(params (string, object?)[] fields)
    {
        var row = new Row();
        foreach (var (name, value) in fields)
            row[name] = value;
        return row;
    }

    private static object? Eval(string text, Row? row = null) =>
        ExpressionParser.Parse(text).Eval(row ?? new Row());

    [Fact]
    public void Literals_Evaluate()
    {
        Assert.Equal(42L, Eval("42"));
        Assert.Equal(2.5, Eval("2.5"));
        Assert.Equal("hi", Eval("'hi'"));
        Assert.Equal(true, Eval("true"));
        Assert.Null(Eval("null"));
    }

    [Fact]
    public void Arithmetic_RespectsPrecedence()
    {
        Assert.Equal(14L, Eval("2 + 3 * 4"));
        Assert.Equal(20L, Eval("(2 + 3) * 4"));
        Assert.Equal(2L, Eval("10 % 4"));
        Assert.Equal(2.5, Eval("5 / 2"));
    }

    [Fact]
    public void Arithmetic_KeepsIntegersIntegral()
    {
        Assert.Equal(7L, Eval("3 + 4"));
        Assert.IsType<long>(Eval("3 + 4"));
    }

    [Fact]
    public void StringConcat_UsesPlus()
    {
        Assert.Equal("hello world", Eval("'hello' + ' ' + 'world'"));
    }

    [Fact]
    public void MissingField_IsNull()
    {
        Assert.Null(Eval("nope"));
        Assert.Equal(false, Eval("nope == 1"));
        Assert.Equal(true, Eval("nope == null"));
    }

    [Fact]
    public void Comparisons_WorkOnNumbersAndText()
    {
        var row = RowWith(("age", 30L), ("name", "Ada"));
        Assert.Equal(true, Eval("age >= 30", row));
        Assert.Equal(false, Eval("age < 30", row));
        Assert.Equal(true, Eval("name == 'Ada'", row));
        Assert.Equal(true, Eval("name != 'Bob'", row));
    }

    [Fact]
    public void Null_NeverOrders()
    {
        Assert.Equal(false, Eval("missing < 5"));
        Assert.Equal(false, Eval("missing > 5"));
        Assert.Equal(true, Eval("missing == null"));
    }

    [Fact]
    public void Logic_ShortCircuits()
    {
        Assert.Equal(true, Eval("true || (1 / 0 == 1)"));
        Assert.Equal(false, Eval("false && (1 / 0 == 1)"));
        Assert.Equal(true, Eval("!false"));
    }

    [Fact]
    public void DivisionByZero_IsNull()
    {
        Assert.Null(Eval("1 / 0"));
        Assert.Null(Eval("1 % 0"));
    }

    [Fact]
    public void Functions_UpperLowerLen()
    {
        var row = RowWith(("name", "Ada Lovelace"));
        Assert.Equal("ADA LOVELACE", Eval("upper(name)", row));
        Assert.Equal("ada lovelace", Eval("lower(name)", row));
        Assert.Equal(12L, Eval("len(name)", row));
        Assert.Equal(0L, Eval("len(missing)", row));
    }

    [Fact]
    public void Functions_CoalesceAndContains()
    {
        var row = RowWith(("a", null), ("b", "fallback"), ("text", "hello world"));
        Assert.Equal("fallback", Eval("coalesce(a, b, 'none')", row));
        Assert.Equal(true, Eval("contains(text, 'world')", row));
        Assert.Equal(true, Eval("startsWith(text, 'hello')", row));
        Assert.Equal(false, Eval("endsWith(text, 'hello')", row));
    }

    [Fact]
    public void Functions_AbsAndRound()
    {
        Assert.Equal(5.0, Eval("abs(-5)"));
        Assert.Equal(4L, Eval("round(3.6)"));
    }

    [Fact]
    public void ParseError_ThrowsPipelineException()
    {
        Assert.Throws<PipelineException>(() => ExpressionParser.Parse("age >"));
        Assert.Throws<PipelineException>(() => ExpressionParser.Parse("'unterminated"));
        Assert.Throws<PipelineException>(() => ExpressionParser.Parse("nosuchfn(1)"));
    }
}
