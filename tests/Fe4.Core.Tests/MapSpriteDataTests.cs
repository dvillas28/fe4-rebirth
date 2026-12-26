using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class MapSpriteDataTests : IDisposable
{
    private static readonly int[][] Zeros = [[0, 0, 0, 0], [0, 0, 0, 0], [0, 0, 0, 0], [0, 0, 0, 0]];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    private static MapSpriteData Data => new(
        new MapSpriteCell(24, -4, -8),
        new MapSpriteCell(32, -8, -16),
        new FrameSequence([0, 1, 2, 1], 16),
        new FrameSequence([0, 1, 2, 3], 10),
        [new MapSpriteWalkOffsets(Zeros, [[8, 8, 8, 8], [0, 3, 10, 7], [0, 0, 0, 0], [0, 0, 0, 0]])],
        new MapSpriteColors(["#0000ff", "#ffffff"], ["#ff0000", "#ffffff"], ["#00ff00", "#ffffff"], ["#ffff00", "#ffffff"], ["#808080", "#808080"]),
        new MapCursorData(8, new MapCursorPosition(-2, 10, 8), new MapCursorPosition(-3, 11, 24)),
        [new("short-00", false, true, null), new("short-01", false, false, null), new("tall-00", true, true, 0)],
        [
            [new("short-00", null, null)],
            [new("tall-00", Gender.Male, 7), new("short-01", Gender.Female, null), new("short-00", null, null)],
        ]);

    public static TheoryData<string, MapSpriteData> InvalidData => new()
    {
        { "size", Data with { Tall = new MapSpriteCell(0, 0, 0) } },
        { "Standing needs ticks and frames between 0 and 2", Data with { Standing = new FrameSequence([3], 16) } },
        { "Walking needs ticks", Data with { Walking = new FrameSequence([0], 0) } },
        { "4 rows of 4", Data with { WalkOffsets = [new MapSpriteWalkOffsets(Zeros, [[1]])] } },
        { "same number of colors", Data with { Colors = Data.Colors with { Enemy = ["#ff0000"] } } },
        { "red is not a color", Data with { Colors = Data.Colors with { Enemy = ["red", "#ffffff"] } } },
        { "player's colors is repeated", Data with { Colors = Data.Colors with { Player = ["#ffffff", "#ffffff"] } } },
        { "cursor", Data with { Cursor = Data.Cursor with { Open = new MapCursorPosition(0, 0, 0) } } },
        { "no sprites", Data with { Sprites = [] } },
        { "set of walk offsets 1", Data with { Sprites = [new("short-00", false, true, 1)] } },
        { "repeated", Data with { Sprites = [.. Data.Sprites, Data.Sprites[0]] } },
        { "last rule of class 0", Data with { Classes = [[new("short-00", Gender.Male, null)]] } },
        { "last rule of class 0", Data with { Classes = [[]] } },
        { "the sprite short-09", Data with { Classes = [[new("short-09", null, null)]] } },
    };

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
        Data.Save(_folder);

        Assert.Equivalent(Data, MapSpriteData.Load(_folder), strict: true);
    }

    [Theory]
    [InlineData(0, Gender.Female, 7, "short-00")]
    [InlineData(1, Gender.Male, 7, "tall-00")]
    [InlineData(1, Gender.Male, 8, "short-00")]
    [InlineData(1, Gender.Female, 7, "short-01")]
    [InlineData(1, Gender.None, 7, "short-00")]
    public void FirstRuleThatFitsDecidesTheSprite(int classId, Gender gender, int characterId, string expected) =>
        Assert.Equal(expected, Data.SpriteOf(classId, gender, characterId).Name);

    [Fact]
    public void UnknownClassIsRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Data.SpriteOf(2, Gender.Male, 1));

    [Theory]
    [MemberData(nameof(InvalidData), DisableDiscoveryEnumeration = true)]
    public void InvalidDataIsRejected(string problem, MapSpriteData data)
    {
        data.Save(_folder);

        var error = Assert.Throws<InvalidDataException>(() => MapSpriteData.Load(_folder));

        Assert.Contains(problem, error.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("not json")]
    public void FileWithSomethingElseIsRejected(string text)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "map-sprites.json"), text);

        Assert.Throws<InvalidDataException>(() => MapSpriteData.Load(_folder));
    }

    [Fact]
    public void MissingFieldIsNamed()
    {
        Data.Save(_folder);
        MissingField.Check(Path.Combine(_folder, "map-sprites.json"), json => json["short"], "x",
            () => MapSpriteData.Load(_folder));
    }
}
