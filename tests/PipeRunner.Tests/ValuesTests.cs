namespace PipeRunner.Tests;

public sealed class ValuesTests
{
    [Fact]
    public void Coerce_InfersInteger() => Assert.Equal(42L, Values.Coerce("42"));

    [Fact]
    public void Coerce_InfersNegativeInteger() => Assert.Equal(-7L, Values.Coerce("-7"));

    [Fact]
    public void Coerce_InfersDouble() => Assert.Equal(3.5, Values.Coerce("3.5"));

    [Fact]
    public void Coerce_InfersBool() => Assert.Equal(true, Values.Coerce("true"));

    [Fact]
    public void Coerce_EmptyBecomesNull() => Assert.Null(Values.Coerce("   "));

    [Fact]
    public void Coerce_NullStaysNull() => Assert.Null(Values.Coerce(null));

    [Fact]
    public void Coerce_LeavesTextAlone() => Assert.Equal("hello", Values.Coerce("hello"));

    [Fact]
    public void ToNumber_ParsesNumericString() => Assert.Equal(12.5, Values.ToNumber("12.5"));

    [Fact]
    public void ToNumber_RejectsNonNumeric() => Assert.Null(Values.ToNumber("abc"));

    [Fact]
    public void Compare_MixesLongAndDouble()
    {
        Assert.True(Values.Compare(2L, 2.5) < 0);
        Assert.Equal(0, Values.Compare(3L, 3.0));
        Assert.True(Values.Compare(4.0, 3L) > 0);
    }

    [Fact]
    public void Compare_NullSortsFirst()
    {
        Assert.True(Values.Compare(null, 1L) < 0);
        Assert.True(Values.Compare("a", null) > 0);
        Assert.Equal(0, Values.Compare(null, null));
    }

    [Fact]
    public void Equal_TreatsNumericTypesAsEqual()
    {
        Assert.True(Values.Equal(5L, 5.0));
        Assert.False(Values.Equal(5L, 6.0));
        Assert.True(Values.Equal("x", "x"));
        Assert.True(Values.Equal(null, null));
        Assert.False(Values.Equal(null, 0L));
    }

    [Fact]
    public void Truthy_CoversAllTypes()
    {
        Assert.False(Values.Truthy(null));
        Assert.False(Values.Truthy(false));
        Assert.False(Values.Truthy(0L));
        Assert.False(Values.Truthy(""));
        Assert.True(Values.Truthy(true));
        Assert.True(Values.Truthy(1L));
        Assert.True(Values.Truthy("x"));
    }
}
