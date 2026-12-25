using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

public class ChapterExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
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
        Assert.Equal([0, 2, 1, null], Prologue.Armies.Select(army => army.HomeCastle));
    }

    [Fact]
    public void ThereAreThreeCastlesAndFiveVillages()
    {
        var castles = Prologue.Locations.Where(location => location.Kind == LocationKind.Castle).ToArray();

        Assert.Equal(["シアルフィ城", "ユングヴィ城", "エバンス城"], castles.Select(castle => castle.JapaneseName));
        Assert.Equal([(60, 10), (33, 23), (5, 13)], castles.Select(castle => (castle.X, castle.Y)));
        Assert.Equal(5, Prologue.Locations.Count(location => location.Kind == LocationKind.Village));
    }

    [Fact]
    public void VillagesHaveGoldAndCastlesDoNot() => Assert.All(
        Prologue.Locations,
        place => Assert.Equal(place.Kind == LocationKind.Village ? 5000 : 0, place.Gold));

    [Fact]
    public void VillagesGiveLessCoverWithEachRaid()
    {
        const int Village = 18;
        const int Ruins = 19;
        var map = BattleMap.From(fixture.Maps.Extract(chapter: 0).Data);
        var place = Prologue.Locations.Single(location => (location.X, location.Y) == (49, 7));

        // The first building to fall is chosen by the number of the village.
        var raided = map.With(place.Damage![0]);

        Assert.Equal((Village, Ruins), (map.TerrainAt(new Tile(50, 6)), raided.TerrainAt(new Tile(50, 6))));
        Assert.Equal(1, Terrains(map).Zip(Terrains(raided)).Count(pair => pair.First != pair.Second));
        Assert.Equal(10, place.Damage.Length);
        Assert.Equal(6, Terrains(map.With(place.Damage[^1])).Count(terrain => terrain == Ruins));

        static IEnumerable<int> Terrains(BattleMap map) =>
            from y in Enumerable.Range(6, 2) from x in Enumerable.Range(48, 3) select map.TerrainAt(new Tile(x, y));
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
