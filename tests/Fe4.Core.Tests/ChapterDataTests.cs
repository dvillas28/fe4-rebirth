using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class ChapterDataTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    private static readonly CastleBanner Banner = new(3, 5, Own: 114, Enemy: 0, Allied: 1, Neutral: 2);

    private static ChapterData Chapter => new(
        10,
        8,
        [
            new("軍", 0, [Allegiance.Own, Allegiance.Enemy]),
            new(null, null, [Allegiance.Enemy, Allegiance.Own]),
        ],
        [
            new(0, LocationKind.Castle, "城", 2, 3, Damage: [new(1, 2, [[13, 14], [45, null]])], Services: [], Banner: Banner, TownSong: 0x6D, EnglishName: "Castle"),
            new(1, LocationKind.Village, null, 9, 7, 700, [new(8, 6, [[null, 6]]), new(8, 6, [[7, 6]])], new(9, 7, [[5]])),
        ],
        [new(1, 2, 3, 0, false, null, null), new(69, 9, 0, 1, true, 4, 0)],
        [new(69, 9, 0, 1, false, 7, 13)]);

    private string FilePath => Path.Combine(_folder, "chapters", "test.json");

    public static TheoryData<string, ChapterData> InvalidChapters => new()
    {
        { "size", Chapter with { MapWidth = 0 } },
        { "no armies", Chapter with { Armies = [] } },
        { "no starting units", Chapter with { StartingUnits = [] } },
        { "Character 1 is at (10, 3), off", Chapter with { StartingUnits = [new(1, 10, 3, 0, false, null, null)] } },
        { "Character 2 is at (0, 8), off", Chapter with { ArrivingUnits = [new(2, 0, 8, 0, false, null, null)] } },
        { "army 2, which does not exist", Chapter with { StartingUnits = [new(1, 2, 3, 2, false, null, null)] } },
        { "Two units start at (2, 3)", Chapter with { StartingUnits = [Chapter.StartingUnits[0], Chapter.StartingUnits[0]] } },
        { "Location 0 is at (-1, 0)", Chapter with { Locations = [Chapter.Locations[0] with { X = -1, Y = 0 }] } },
        { "damage of location 1 needs 2", WithDamage(new TileChange(8, 6, [[6]])) },
        { "damage of location 1 is at (10, 6), off", WithDamage(new(8, 6, [[6]]), new(8, 6, [[6, 6, 6]])) },
        { "tile 1024, which does not exist", WithDamage(new(8, 6, [[6]]), new(8, 6, [[1024]])) },
        { "banner of location 0 is at (3, 8), off", WithBanner(0, Banner with { Y = 8 }) },
        { "banner of location 0 has a tile that does not exist", WithBanner(0, Banner with { Neutral = 1024 }) },
        { "Location 1 has a banner, but it is not a castle", WithBanner(1, Banner) },
        { "location is repeated", Chapter with { Locations = [Chapter.Locations[0], Chapter.Locations[0]] } },
        { "location 1, which is not a castle", WithArmy(0, army => army with { HomeCastle = 1 }) },
        { "relation with each of the 2", WithArmy(1, army => army with { Relations = [Allegiance.Enemy] }) },
        { "do not agree", WithArmy(1, army => army with { Relations = [Allegiance.Allied, Allegiance.Own] }) },
        { "its own", WithArmy(1, army => army with { Relations = [Allegiance.Enemy, Allegiance.Neutral] }) },
    };

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void SavedChapterLoadsTheSame()
    {
        Chapter.Save(FilePath);

        Assert.Equivalent(Chapter, ChapterData.Load(FilePath), strict: true);
    }

    [Fact]
    public void SideOfAUnitIsItsArmysRelationWithThePlayer() =>
        Assert.Equal([Allegiance.Own, Allegiance.Enemy], Chapter.StartingUnits.Select(Chapter.SideOf));

    [Theory]
    [MemberData(nameof(InvalidChapters), DisableDiscoveryEnumeration = true)]
    public void InvalidChapterIsRejected(string problem, ChapterData chapter)
    {
        chapter.Save(FilePath);

        var error = Assert.Throws<InvalidDataException>(() => ChapterData.Load(FilePath));

        Assert.Contains(problem, error.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("not json")]
    public void FileThatIsNotAChapterIsRejected(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, text);

        Assert.Throws<InvalidDataException>(() => ChapterData.Load(FilePath));
    }

    private static ChapterData WithDamage(params TileChange[] damage) =>
        Chapter with { Locations = [Chapter.Locations[0], Chapter.Locations[1] with { Damage = damage }] };

    private static ChapterData WithBanner(int location, CastleBanner banner)
    {
        var locations = Chapter.Locations;
        locations[location] = locations[location] with { Banner = banner };
        return Chapter with { Locations = locations };
    }

    private static ChapterData WithArmy(int number, Func<ArmyData, ArmyData> change)
    {
        var armies = Chapter.Armies;
        armies[number] = change(armies[number]);
        return Chapter with { Armies = armies };
    }

    [Theory]
    [InlineData("locations", 0, "x")]
    [InlineData("locations", 0, "damage")]
    [InlineData("locations", 0, "japaneseName")]
    [InlineData("locations", 0, "services")]
    [InlineData("locations", 0, "banner")]
    [InlineData("locations", 0, "townSong")]
    [InlineData("locations", 1, "damage")]
    [InlineData("locations", 1, "closed")]
    [InlineData("startingUnits", 1, "ai")]
    [InlineData("arrivingUnits", 0, "ai")]
    public void MissingFieldIsNamed(string collection, int index, string field)
    {
        Chapter.Save(FilePath);
        MissingField.Check(FilePath, json => json[collection]![index], field, () => ChapterData.Load(FilePath));
    }
}
