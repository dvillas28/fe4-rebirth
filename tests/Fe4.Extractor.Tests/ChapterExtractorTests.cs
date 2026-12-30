using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public class ChapterExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Ruins = 19;

    private const int Sigurd = 1;
    private const int Naoise = 2;
    private const int Alec = 3;
    private const int Arden = 4;
    private const int Midir = 7;
    private const int Gerrard = 64;

    private ChapterData Prologue => fixture.Prologue;

    [Fact]
    public void UnitsStartAndArriveInTheirTiles()
    {
        Assert.Equal((37, 15), (Prologue.StartingUnits.Length, Prologue.ArrivingUnits.Length));
        Assert.Equal((60, 13), TileOf(Sigurd));
        Assert.Equal((59, 12), TileOf(Naoise));
        Assert.Equal((61, 12), TileOf(Alec));
        Assert.Equal((5, 13), TileOf(Gerrard));
        Assert.True(Unit(Gerrard).IsLeader);
        Assert.Null(Unit(Gerrard).Formation);
    }

    [Theory]
    [InlineData(Sigurd, Allegiance.Own)]
    [InlineData(Arden, Allegiance.Own)]
    [InlineData(Midir, Allegiance.Allied)]
    [InlineData(Gerrard, Allegiance.Enemy)]
    public void EachArmyHasItsRelationWithThePlayer(int character, Allegiance expected) =>
        Assert.Equal(expected, Prologue.Armies[ChapterData.PlayerArmy].Relations[Unit(character).Army]);

    [Fact]
    public void ArmiesHaveNamesAndHomes()
    {
        Assert.Equal(["シグルド軍", "エバンス軍", "ユングヴィ軍", null], Prologue.Armies.Select(army => army.JapaneseName));
        Assert.Equal(["Sigurd's", "Evans", "Jungby", null], Prologue.Armies.Select(army => army.EnglishName));
        Assert.Equal([0, 2, 1, null], Prologue.Armies.Select(army => army.HomeCastle));
    }

    [Fact]
    public void ThereAreThreeCastlesAndFiveVillages()
    {
        var castles = Prologue.Locations.Where(location => location.Kind == LocationKind.Castle).ToArray();

        Assert.Equal(["シアルフィ城", "ユングヴィ城", "エバンス城"], castles.Select(castle => castle.JapaneseName));
        Assert.Equal(["Chalphy", "Jungby", "Evans"], castles.Select(castle => castle.EnglishName));
        Assert.Equal([(60, 10), (33, 23), (5, 13)], castles.Select(castle => (castle.X, castle.Y)));
        Assert.Equal(5, Prologue.Locations.Count(location => location.Kind == LocationKind.Village));
    }

    [Fact]
    public void WithoutTheEnglishRomCastlesOnlyHaveTheirJapaneseNames()
    {
        var prologue = new ChapterExtractor(fixture.Original)
            .ExtractPrologue(fixture.Maps.Extract(chapter: 0).Data, fixture.JapaneseData.Characters);

        Assert.All(prologue.Locations, place => Assert.Null(place.EnglishName));
        Assert.Equal(3, prologue.Locations.Count(place => place.JapaneseName is not null));
    }

    [Fact]
    public void AnotherAreaOfTheCastlesStopsTheExtraction()
    {
        // How far they go to the right.
        var chapters = new ChapterExtractor(fixture.Damaged(DamageExtractor.TypeAddress(fixture.Original, type: 0) + 4, 2));

        var error = Assert.Throws<RomException>(
            () => chapters.ExtractPrologue(fixture.Maps.Extract(chapter: 0).Data, fixture.JapaneseData.Characters));

        Assert.Contains("unknown area, (-1, -1, 2, 2)", error.Message);
    }

    [Fact]
    public void EachCastleHasTheBannersOfItsLook() => Assert.Equal(
        [new(61, 12, 114, 0, 1, 2), new(34, 25, 117, 32, 33, 34), new(6, 15, 114, 0, 1, 2)],
        Prologue.Locations.Where(place => place.Kind == LocationKind.Castle).Select(castle => castle.Banner!));

    [Fact]
    public void EachTownHasTheSongOfItsCountry()
    {
        Assert.Equal(
            [0x6D, 0x6D, 0x88],
            Prologue.Locations.Where(place => place.Kind == LocationKind.Castle).Select(castle => castle.TownSong!.Value));
        Assert.All(Prologue.Locations.Where(place => place.Kind == LocationKind.Village), village => Assert.Null(village.TownSong));
    }

    [Theory]
    [InlineData(59, 11, 79, "unknown look")]
    [InlineData(59, 11, 81, "unknown look")]
    [InlineData(59, 11, 89, "unknown look")]
    [InlineData(61, 12, 0, "does not start with the player's banner")]
    public void UnknownCastleStopsTheExtraction(int x, int y, int tile, string problem)
    {
        var map = fixture.Maps.Extract(chapter: 0).Data;
        map.Tiles[y][x] = tile;

        var error = Assert.Throws<RomException>(() => fixture.Chapters.ExtractPrologue(map, []));

        Assert.Contains(problem, error.Message);
    }

    [Fact]
    public void EvansHasNoTownAndTheOthersHaveNoItemShop()
    {
        TownService[] services = [TownService.Augury, TownService.Depot, TownService.RepairShop, TownService.SecondhandShop];

        Assert.Equal(
            [services, services, []],
            Prologue.Locations.Where(place => place.Kind == LocationKind.Castle).Select(castle => castle.Services!.Order().ToArray()));
        Assert.All(Prologue.Locations.Where(place => place.Kind == LocationKind.Village), village => Assert.Null(village.Services));
    }

    [Fact]
    public void VillagesHaveGoldAndCastlesDoNot() => Assert.All(
        Prologue.Locations,
        place => Assert.Equal(place.Kind == LocationKind.Village ? 5000 : 0, place.Gold));

    [Fact]
    public void FirstBuildingToFallDependsOnTheVillage()
    {
        const int Village = 18;
        var map = BattleMap.From(fixture.Maps.Extract(chapter: 0).Data);
        var place = Prologue.Locations.Single(location => (location.X, location.Y) == (49, 7));

        var raided = map.With(place.Damage![0]);

        Assert.Equal((Village, Ruins), (map.TerrainAt(new Tile(50, 6)), raided.TerrainAt(new Tile(50, 6))));
    }

    [Fact]
    public void VillagesFallToRuinsInStages()
    {
        var map = BattleMap.From(fixture.Maps.Extract(chapter: 0).Data);

        // Some raids only change how a building looks, so the count does not grow with each one.
        Assert.All(
            Prologue.Locations.Where(location => location.Kind == LocationKind.Village),
            place => Assert.Equal(
                [1, 1, 2, 2, 3, 3, 4, 4, 5, 6],
                place.Damage!.Select(damage => RuinsAround(place, map.With(damage)))));

        static int RuinsAround(LocationData place, BattleMap map) => (
            from y in Enumerable.Range(place.Y - 1, 2)
            from x in Enumerable.Range(place.X - 1, 3)
            select map.TerrainAt(new Tile(x, y))).Count(terrain => terrain == Ruins);
    }

    [Fact]
    public void UnknownCharacterStopsTheExtraction()
    {
        var map = fixture.Maps.Extract(chapter: 0).Data;

        var error = Assert.Throws<RomException>(() => fixture.Chapters.ExtractPrologue(map, []));

        Assert.Contains("does not exist", error.Message);
    }

    private UnitPlacement Unit(int character) =>
        Assert.Single(Prologue.StartingUnits, unit => unit.CharacterId == character);

    private (int X, int Y) TileOf(int character) => (Unit(character).X, Unit(character).Y);
}
