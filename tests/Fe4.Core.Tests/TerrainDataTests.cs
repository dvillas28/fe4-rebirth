using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class TerrainDataTests : IDisposable
{
    private const int Easy = 0;
    private const int Hard = 1;
    private const int Closed = 2;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    private static TerrainData Data => new(
        [.. Enumerable.Range(0, 26).Select(id => new TerrainInfo(id, $"地形{id}", id == 0 ? null : $"Terrain {id}"))],
        [3, 11, 20, 30, 40, 50, 60, 999],
        [.. Enumerable.Range(0, 15).Select(_ => Row<int?>(0, 7, null))],
        [Row(-15, 25, 0), Row(5, 0, 0)]);

    public static TheoryData<string, TerrainData> InvalidData => new()
    {
        { "terrains needs 26 terrains, but has 25", Data with { Terrains = Data.Terrains[1..] } },
        { "'terrains'", Data with { Terrains = null! } },
        { "terrains[4] is empty", Data with { Terrains = Replace(Data.Terrains, 4, null!) } },
        { "terrains[4].id is 3, which is repeated", Data with { Terrains = Replace(Data.Terrains, 4, new(3, "森")) } },
        { "terrains[4].id is 26", Data with { Terrains = Replace(Data.Terrains, 4, new(26, "森")) } },
        { "terrains[4].id is -1", Data with { Terrains = Replace(Data.Terrains, 4, new(-1, "森")) } },
        { "'japaneseName'", Data with { Terrains = Replace(Data.Terrains, 4, new(4, null!)) } },
        { "moveCosts needs 8 costs, but has 1", Data with { MoveCosts = [7] } },
        { "moveCosts[2] is 0", Data with { MoveCosts = Replace(Data.MoveCosts, 2, 0) } },
        { "moveCostIndexes needs 15 rows, but has 14", Data with { MoveCostIndexes = Data.MoveCostIndexes[1..] } },
        { "moveCostIndexes[3] needs 26 values, one for each terrain, but has 25", Data with { MoveCostIndexes = Replace(Data.MoveCostIndexes, 3, new int?[25]) } },
        { "moveCostIndexes[3][1] (Infantry) is 8", Data with { MoveCostIndexes = Replace(Data.MoveCostIndexes, 3, Row<int?>(0, 8, 0)) } },
        { "moveCostIndexes[3][0] (Infantry) is -1", Data with { MoveCostIndexes = Replace(Data.MoveCostIndexes, 3, Row<int?>(-1, 0, 0)) } },
        { "avoid needs 2 rows, but has 1", Data with { Avoid = [Data.Avoid[0]] } },
        { "avoid[1] needs 26 values, one for each terrain, but has 27", Data with { Avoid = [Data.Avoid[0], new int[27]] } },
    };

    private string FilePath => Path.Combine(_folder, "terrain.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void SavedDataLoadsTheSame()
    {
        Data.Save(FilePath);

        var loaded = TerrainData.Load(FilePath);

        Assert.Equivalent(Data, loaded, strict: true);
        // Equivalent does not look at the order of a collection.
        Assert.Equal(Data.MoveCosts, loaded.MoveCosts);
        Assert.Equal(Data.MoveCostIndexes, loaded.MoveCostIndexes);
        Assert.Equal(Data.Avoid, loaded.Avoid);
    }

    [Theory]
    [InlineData(Easy, 3)]
    [InlineData(Hard, 999)]
    [InlineData(Closed, null)]
    public void FirstCostAHighCostAndNoEntryAreDifferent(int terrain, int? expected) =>
        Assert.Equal(expected, Data.MoveCostOf(terrain, MovementType.Infantry));

    [Fact]
    public void EachMovementTypeHasItsRow()
    {
        var data = Data with
        {
            MoveCostIndexes = Replace(Data.MoveCostIndexes, (int)MovementType.DarkPrince, Row<int?>(null, 1, 2)),
        };

        Assert.Null(data.MoveCostOf(Easy, MovementType.DarkPrince));
        Assert.Equal(20, data.MoveCostOf(Closed, MovementType.DarkPrince));
        Assert.Equal(3, data.MoveCostOf(Easy, MovementType.Ballistician));
    }

    [Theory]
    [InlineData(Easy, 0, -15)]
    [InlineData(Hard, 0, 25)]
    [InlineData(Easy, 1, 5)]
    public void AvoidDependsOnTheTableOfTheClass(int terrain, int avoidTable, int expected) =>
        Assert.Equal(expected, Data.AvoidOf(terrain, avoidTable));

    [Fact]
    public void UnknownTerrainOrTableIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>("terrain", () => Data.MoveCostOf(26, MovementType.Flying));
        Assert.Throws<ArgumentOutOfRangeException>("movementType", () => Data.MoveCostOf(0, (MovementType)15));
        Assert.Throws<ArgumentOutOfRangeException>("terrain", () => Data.AvoidOf(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>("avoidTable", () => Data.AvoidOf(0, 2));
    }

    [Theory]
    [MemberData(nameof(InvalidData), DisableDiscoveryEnumeration = true)]
    public void InvalidDataIsRejected(string problem, TerrainData data)
    {
        data.Save(FilePath);

        var error = Assert.Throws<InvalidDataException>(() => TerrainData.Load(FilePath));

        Assert.Contains(problem, error.Message);
        Assert.Contains("Run the extractor again", error.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("not json")]
    public void FileWithSomethingElseIsRejected(string text)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, text);

        Assert.Throws<InvalidDataException>(() => TerrainData.Load(FilePath));
    }

    /// <summary>A row where every terrain after the first two is the same.</summary>
    private static T[] Row<T>(T easy, T hard, T others) => [easy, hard, .. Enumerable.Repeat(others, 24)];

    private static T[] Replace<T>(T[] values, int index, T value) => [.. values[..index], value, .. values[(index + 1)..]];

    [Fact]
    public void MissingFieldIsNamed()
    {
        Data.Save(FilePath);
        MissingField.Check(FilePath, json => json["terrains"]![0], "id",
            () => TerrainData.Load(FilePath));
    }
}
