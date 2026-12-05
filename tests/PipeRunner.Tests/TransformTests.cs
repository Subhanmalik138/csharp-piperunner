using PipeRunner.Transforms;

namespace PipeRunner.Tests;

public sealed class TransformTests
{
    private static Row Make(params (string, object?)[] fields)
    {
        var row = new Row();
        foreach (var (name, value) in fields)
            row[name] = value;
        return row;
    }

    private static List<Row> Sample() => new()
    {
        Make(("id", 1L), ("region", "north"), ("amount", 120L)),
        Make(("id", 2L), ("region", "south"), ("amount", 45L)),
        Make(("id", 3L), ("region", "north"), ("amount", 300L)),
        Make(("id", 2L), ("region", "south"), ("amount", 45L)),
    };

    [Fact]
    public void Filter_KeepsMatchingRowsOnly()
    {
        var result = new FilterTransform("amount > 100 && region == 'north'").Apply(Sample()).ToList();
        Assert.Equal(2, result.Count);
        Assert.Equal(1L, result[0]["id"]);
        Assert.Equal(3L, result[1]["id"]);
    }

    [Fact]
    public void Map_SetsComputedFieldsAndRemoves()
    {
        var result = new MapTransform(
            new Dictionary<string, string> { ["doubled"] = "amount * 2", ["label"] = "'order-' + id" },
            new[] { "region" }).Apply(Sample()).ToList();
        Assert.Equal(240L, result[0]["doubled"]);
        Assert.Equal("order-1", result[0]["label"]);
        Assert.False(result[0].Has("region"));
        Assert.Equal(120L, Sample()[0]["amount"]); // source rows untouched
    }

    [Fact]
    public void Map_CanReferenceEarlierSetFields()
    {
        var result = new MapTransform(
            new Dictionary<string, string> { ["a"] = "amount + 1", ["b"] = "a * 10" }, null)
            .Apply(Sample()).ToList();
        Assert.Equal(1210L, result[0]["b"]);
    }

    [Fact]
    public void Rename_RenamesField()
    {
        var result = new RenameTransform(new Dictionary<string, string> { ["amount"] = "total" })
            .Apply(Sample()).ToList();
        Assert.Equal(120L, result[0]["total"]);
        Assert.False(result[0].Has("amount"));
    }

    [Fact]
    public void Sort_OrdersNumericallyAscending()
    {
        var result = new SortTransform("amount", desc: false).Apply(Sample()).ToList();
        Assert.Equal(new object?[] { 45L, 45L, 120L, 300L }, result.Select(r => r["amount"]).ToArray());
    }

    [Fact]
    public void Sort_DescendingIsStable()
    {
        var result = new SortTransform("amount", desc: true).Apply(Sample()).ToList();
        Assert.Equal(300L, result[0]["amount"]);
        Assert.Equal(120L, result[1]["amount"]);
        // The two 45s keep their original relative order (id 2 before id 2-duplicate).
        Assert.Equal(2L, result[2]["id"]);
        Assert.Equal(2L, result[3]["id"]);
    }

    [Fact]
    public void Limit_TakesWithOffset()
    {
        var result = new LimitTransform(2, 1).Apply(Sample()).ToList();
        Assert.Equal(2, result.Count);
        Assert.Equal(2L, result[0]["id"]);
        Assert.Equal(3L, result[1]["id"]);
    }

    [Fact]
    public void Dedupe_KeepsFirstOccurrence()
    {
        var result = new DedupeTransform(new[] { "id" }).Apply(Sample()).ToList();
        Assert.Equal(3, result.Count);
        Assert.Equal(new object?[] { 1L, 2L, 3L }, result.Select(r => r["id"]).ToArray());
    }

    [Fact]
    public void Dedupe_DistinguishesTypes()
    {
        var rows = new List<Row>
        {
            Make(("v", 1L)),
            Make(("v", "1")),
            Make(("v", 1L)),
        };
        var result = new DedupeTransform(new[] { "v" }).Apply(rows).ToList();
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void Aggregate_GroupsAndSums()
    {
        var result = new AggregateTransform(
            new[] { "region" },
            new[]
            {
                new AggregationDefinition("sum", "amount", "total"),
                new AggregationDefinition("count", "", "orders"),
                new AggregationDefinition("avg", "amount", "average"),
                new AggregationDefinition("max", "amount", "biggest"),
            }).Apply(Sample()).ToList();
        Assert.Equal(2, result.Count);
        var north = result.First(r => (string)r["region"]! == "north");
        Assert.Equal(420L, north["total"]);
        Assert.Equal(2L, north["orders"]);
        Assert.Equal(210.0, north["average"]);
        Assert.Equal(300L, north["biggest"]);
    }

    [Fact]
    public void Aggregate_WithoutGroupByAggregatesAll()
    {
        var result = new AggregateTransform(
            Array.Empty<string>(),
            new[] { new AggregationDefinition("count", "", "n"), new AggregationDefinition("min", "amount", "smallest") })
            .Apply(Sample()).ToList();
        Assert.Single(result);
        Assert.Equal(4L, result[0]["n"]);
        Assert.Equal(45L, result[0]["smallest"]);
    }
}
