namespace PipeRunner.Tests;

public sealed class RowTests
{
    [Fact]
    public void MissingField_ReadsAsNull()
    {
        var row = new Row();
        Assert.Null(row["nope"]);
        Assert.False(row.Has("nope"));
    }

    [Fact]
    public void FieldNames_AreCaseInsensitive()
    {
        var row = new Row();
        row["Name"] = "Ada";
        Assert.Equal("Ada", row["name"]);
        Assert.Equal("Ada", row["NAME"]);
        Assert.True(row.Has("nAmE"));
    }

    [Fact]
    public void Columns_FollowInsertionOrder()
    {
        var row = new Row();
        row["b"] = 2L;
        row["a"] = 1L;
        Assert.Equal(new[] { "b", "a" }, row.Columns);
    }

    [Fact]
    public void Rename_KeepsColumnPosition()
    {
        var row = Row.From(new Dictionary<string, object?> { ["a"] = 1L, ["b"] = 2L });
        row.Rename("a", "alpha");
        Assert.Equal(new[] { "alpha", "b" }, row.Columns);
        Assert.Equal(1L, row["alpha"]);
        Assert.False(row.Has("a"));
    }

    [Fact]
    public void Remove_DropsColumnAndValue()
    {
        var row = Row.From(new Dictionary<string, object?> { ["a"] = 1L, ["b"] = 2L });
        Assert.True(row.Remove("a"));
        Assert.False(row.Remove("a"));
        Assert.Equal(new[] { "b" }, row.Columns);
    }

    [Fact]
    public void Clone_IsIndependent()
    {
        var row = Row.From(new Dictionary<string, object?> { ["a"] = 1L });
        var copy = row.Clone();
        copy["a"] = 99L;
        Assert.Equal(1L, row["a"]);
    }
}
