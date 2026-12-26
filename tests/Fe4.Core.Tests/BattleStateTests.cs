using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class BattleStateTests
{
    private static readonly BattleMap Map = new([[3, 4, 3], [25, 3, 0]]);

    private static readonly ArmyData[] Armies =
    [
        new("味方", null, [Allegiance.Own, Allegiance.Enemy]),
        new("敵", null, [Allegiance.Enemy, Allegiance.Own]),
    ];

    private static readonly BattleUnit Ally = TestData.Unit(0);
    private static readonly BattleUnit Foe = TestData.Unit(1) with { Army = 1, Position = new Tile(2, 1) };

    public static TheoryData<string, BattleUnit> InvalidUnits => new()
    {
        { "Units 0 and 1 are both at (0, 0)", Foe with { Position = Ally.Position } },
        { "Unit 1 is at (3, 0), off the 3x2 map", Foe with { Position = new Tile(3, 0) } },
        { "Unit 1 is at (0, -1), off the 3x2 map", Foe with { Position = new Tile(0, -1) } },
        { "army 2, which does not exist", Foe with { Army = 2 } },
        { "army -1, which does not exist", Foe with { Army = -1 } },
        { "unit number 0 is repeated", Foe with { Id = 0 } },
    };

    public static TheoryData<string, int[][]> InvalidMaps => new()
    {
        { "no tiles", [] },
        { "no tiles", [[]] },
        { "Row 1 of terrain has 1 tiles instead of 2", [[3, 3], [3]] },
        { "Tile (1, 0) has terrain 26", [[3, 26]] },
        { "Tile (0, 1) has terrain -1", [[3], [-1]] },
    };

    [Fact]
    public void TellsWhoAndWhatIsOnATile()
    {
        var state = new BattleState(Map, Armies, [Ally, Foe]);

        Assert.Same(Foe, state.UnitAt(new Tile(2, 1)));
        Assert.Null(state.UnitAt(new Tile(1, 1)));
        Assert.Equal(25, state.Map.TerrainAt(new Tile(0, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.Map.TerrainAt(new Tile(0, 2)));
        Assert.Equal(Allegiance.Enemy, state.RelationBetween(Ally, Foe));
        Assert.Equal(Allegiance.Own, state.RelationBetween(Foe, Foe));
    }

    [Fact]
    public void BannerTellsWhoHasTheCastle()
    {
        var banner = new CastleBanner(1, 1, Own: 10, Enemy: 11, Allied: 12, Neutral: 13);
        var castle = new LocationData(0, LocationKind.Castle, "城", 1, 0, Banner: banner);
        var plain = castle with { Id = 1, Banner = null };
        ArmyData[] armies =
        [
            new("味方", 0, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied, Allegiance.Neutral]),
            new("敵", null, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy, Allegiance.Enemy]),
            new("友", null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own, Allegiance.Neutral]),
            new("中立", null, [Allegiance.Neutral, Allegiance.Enemy, Allegiance.Neutral, Allegiance.Own]),
        ];
        var state = new BattleState(Map, armies, [Ally], [castle, plain]);

        Assert.Equal(10, state.BannerOf(castle));
        Assert.Equal([11, 12, 13], Enumerable.Range(1, 3).Select(army => state.WithCastleOwner(castle.Id, army).BannerOf(castle)));
        Assert.Null(state.WithDestroyed(castle.Id).BannerOf(castle));
        Assert.Null(state.BannerOf(castle with { Id = 5 }));
        Assert.Null(state.WithCastleOwner(plain.Id, 1).BannerOf(plain));
    }

    [Fact]
    public void ChangingAUnitLeavesTheOldStateAsItWas()
    {
        var before = new BattleState(Map, Armies, [Ally, Foe]);

        var after = before.With(Ally with { Position = new Tile(1, 0), Hp = 7 });

        Assert.Equal((new Tile(1, 0), 7), (after.Unit(0).Position, after.Unit(0).Hp));
        Assert.Null(after.UnitAt(new Tile(0, 0)));
        Assert.Same(Foe, after.Unit(1));
        Assert.Same(Ally, before.Unit(0));
        Assert.Same(Ally, before.UnitAt(new Tile(0, 0)));
        Assert.Null(before.UnitAt(new Tile(1, 0)));
    }

    [Fact]
    public void ChangeThatIsNotPossibleIsRejected()
    {
        var state = new BattleState(Map, Armies, [Ally, Foe]);

        Assert.Throws<InvalidOperationException>(() => state.With(Ally with { Position = Foe.Position }));
        Assert.Throws<ArgumentException>(() => state.With(Ally with { Id = 5 }));
    }

    [Theory]
    [MemberData(nameof(InvalidUnits), DisableDiscoveryEnumeration = true)]
    public void InvalidUnitIsRejected(string problem, BattleUnit unit)
    {
        var error = Assert.Throws<InvalidOperationException>(() => new BattleState(Map, Armies, [Ally, unit]));

        Assert.Contains(problem, error.Message);
    }

    [Theory]
    [MemberData(nameof(InvalidMaps), DisableDiscoveryEnumeration = true)]
    public void InvalidMapIsRejected(string problem, int[][] terrain)
    {
        var error = Assert.Throws<ArgumentException>(() => new BattleMap(terrain));

        Assert.Contains(problem, error.Message);
    }

    [Theory]
    [InlineData("There are 1 rows of areas instead of 2", new[] { 0, 0 })]
    [InlineData("Row 1 of areas has 1 tiles instead of 2", new[] { 0, 0 }, new[] { 0 })]
    [InlineData("Tile (1, 1) has areas 64", new[] { 0, 0 }, new[] { 0, 64 })]
    [InlineData("Tile (0, 0) has areas -1", new[] { -1, 0 }, new[] { 0, 0 })]
    public void InvalidAreasAreRejected(string problem, params int[][] areas)
    {
        var error = Assert.Throws<ArgumentException>(() => new BattleMap([[3, 3], [3, 3]], areas));

        Assert.Contains(problem, error.Message);
    }

    [Fact]
    public void AreasStartClosedAndStayAsTheyWereWhenAUnitChanges()
    {
        Assert.Equal(0, new BattleState(Map, Armies, [Ally]).OpenAreas);

        var state = new BattleState(Map, Armies, [Ally], openAreas: 5);

        Assert.Equal(5, state.With(Ally with { Hp = 7 }).OpenAreas);
    }

    [Fact]
    public void MapTakesTheTerrainAndAreasOfEachTile()
    {
        var terrains = new int[MapData.TileCount];
        (terrains[7], terrains[1023]) = (4, 25);

        var map = BattleMap.From(new MapData(
            2, 2, [[7, 1023], [0, 7]], [[0, 1], [32, 0]], terrains, new TileAnimation(1, 1, [])));

        Assert.Equal((2, 2), (map.Width, map.Height));
        Tile[] tiles = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)];
        Assert.Equal([4, 25, 0, 4], tiles.Select(map.TerrainAt));
        Assert.Equal([0, 1, 32, 0], tiles.Select(map.AreasAt));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.AreasAt(new Tile(2, 0)));
        Assert.Equal(0, Map.AreasAt(new Tile(0, 0)));
    }

    [Fact]
    public void MapTakesTheTerrainOfTheTilesThatReplaceOthers()
    {
        var terrains = new int[MapData.TileCount];
        (terrains[7], terrains[9]) = (4, 19);
        var map = BattleMap.From(new MapData(2, 2, [[7, 7], [7, 7]], [[0, 1], [32, 0]], terrains, new TileAnimation(1, 1, [])));

        var changed = map.With(new TileChange(0, 1, [[null, 9]]));

        Tile[] tiles = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)];
        Assert.Equal([4, 4, 4, 19], tiles.Select(changed.TerrainAt));
        Assert.Equal([0, 1, 32, 0], tiles.Select(changed.AreasAt));
        Assert.Equal(4, map.TerrainAt(new Tile(1, 1)));
        Assert.Throws<InvalidOperationException>(() => Map.With(new TileChange(0, 0, [[9]])));
    }

    [Fact]
    public void MapDoesNotChangeWithTheRowsItCameFrom()
    {
        int[][] rows = [[3]];
        var map = new BattleMap(rows);

        rows[0][0] = 4;

        Assert.Equal(3, map.TerrainAt(new Tile(0, 0)));
    }
}
