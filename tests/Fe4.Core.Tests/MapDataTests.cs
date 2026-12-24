using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class MapDataTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    private static MapData Map => new(
        3,
        2,
        [[1, 2, 3], [4, 5, 1023]],
        [[0, 0, 0], [0, 1, 63]],
        new TileAnimation(32, 8, [2, 5]));

    public static TheoryData<string, MapData> InvalidMaps => new()
    {
        { "size", Map with { Width = 0 } },
        { "Tiles has 2 rows instead of 3", Map with { Height = 3 } },
        { "row 0, has 3 columns instead of 4", Map with { Width = 4 } },
        { "1024", Map with { Tiles = [[1, 2, 3], [4, 5, 1024]] } },
        { "64", Map with { Areas = [[0, 0, 0], [0, 0, 64]] } },
        { "Animated tiles has -1", Map with { Animation = new TileAnimation(32, 8, [-1]) } },
        { "repeated", Map with { Animation = new TileAnimation(32, 8, [2, 2]) } },
        { "at least one frame", Map with { Animation = new TileAnimation(0, 8, [2]) } },
    };

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void SavedMapLoadsTheSame()
    {
        Map.Save(_folder);

        var loaded = MapData.Load(_folder);

        Assert.Equivalent(Map, loaded, strict: true);
    }

    [Fact]
    public void EachRowOfTheMapIsOneLineOfTheFile()
    {
        Map.Save(_folder);

        Assert.Contains("    [4, 5, 1023]", File.ReadAllLines(Path.Combine(_folder, "map.json")));
    }

    [Theory]
    [MemberData(nameof(InvalidMaps), DisableDiscoveryEnumeration = true)]
    public void InvalidMapIsRejected(string problem, MapData map)
    {
        map.Save(_folder);

        var error = Assert.Throws<InvalidDataException>(() => MapData.Load(_folder));

        Assert.Contains(problem, error.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("not json")]
    public void FileThatIsNotAMapIsRejected(string text)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "map.json"), text);

        Assert.Throws<InvalidDataException>(() => MapData.Load(_folder));
    }
}
