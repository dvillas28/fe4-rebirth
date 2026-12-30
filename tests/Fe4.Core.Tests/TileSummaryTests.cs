using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

public sealed class TileSummaryTests
{
    private const int Peak = 0;
    private const int Thicket = 1;
    private const int Cliff = 2;
    private const int Plain = 3;
    private const int CastleTerrain = 9;
    private const int Rampart = 13;
    private const int Church = 22;

    // Where the castle is guarded. Its gate is two tiles below.
    private static readonly Tile Keep = new(3, 3);

    private static readonly LocationData Castle = new(5, LocationKind.Castle, "城", Keep.X, Keep.Y);
    private static readonly LocationData Village = new(6, LocationKind.Village, null, 7, 6);

    private static readonly TerrainData Terrains = TestData.Terrain with
    {
        Avoid = [[.. Enumerable.Range(0, TerrainData.TerrainCount).Select(id => id * 10 - 20)], new int[TerrainData.TerrainCount]],
    };

    [Theory]
    [InlineData(Plain, 10, false)]
    [InlineData(Thicket, -10, false)]
    [InlineData(CastleTerrain, 70, true)]
    [InlineData(Church, 200, true)]
    [InlineData(Peak, null, false)]
    [InlineData(Cliff, null, false)]
    [InlineData(Rampart, null, false)]
    public void ATerrainTellsItsAvoidOnTheGroundAndWhetherItHeals(int terrain, int? avoid, bool heals) =>
        Assert.Equal(new TileSummary(terrain, avoid, heals, null, null), At(State(terrain), new Tile(8, 0)));

    [Fact]
    public void ACastleTakesFromTheRowAboveItsKeepToItsGate()
    {
        var state = State(Plain);
        var tiles = from y in Enumerable.Range(0, 8) from x in Enumerable.Range(0, 9) select new Tile(x, y);

        var found = tiles.Where(tile => At(state, tile).Castle is not null).ToArray();

        Assert.Equal(from y in new[] { 2, 3, 4, 5 } from x in new[] { 2, 3, 4 } select new Tile(x, y), found);
        // The village goes by its terrain.
        Assert.Null(At(state, new Tile(Village.X, Village.Y)).Castle);
    }

    [Theory]
    [InlineData(0, Allegiance.Own)]
    [InlineData(1, Allegiance.Enemy)]
    [InlineData(2, Allegiance.Allied)]
    [InlineData(3, Allegiance.Neutral)]
    [InlineData(null, null)]
    public void ACastleHasTheSideOfItsOwner(int? owner, Allegiance? side)
    {
        var summary = At(State(Plain, owner), Keep);

        Assert.Equal((Castle, side), (summary.Castle, summary.Side));
        // It goes on telling its terrain.
        Assert.Equal((Plain, 10), (summary.Terrain, summary.Avoid));
    }

    [Fact]
    public void ATileOffTheMapIsRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => At(State(Plain), new Tile(9, 0)));

    private static TileSummary At(BattleState state, Tile tile) => TileSummary.Of(state, tile, Terrains);

    /// <summary>A map where every tile has the same terrain.</summary>
    private static BattleState State(int terrain, int? owner = null)
    {
        Allegiance[] sides = [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied, Allegiance.Neutral];
        ArmyData[] armies =
        [
            new("軍", null, sides),
            .. sides[1..].Select((side, i) => new ArmyData("軍", null, [side, .. Enumerable.Range(1, 3).Select(j => j == i + 1 ? Allegiance.Own : Allegiance.Neutral)])),
        ];
        var map = new BattleMap([.. Enumerable.Range(0, 8).Select(_ => Enumerable.Repeat(terrain, 9).ToArray())]);
        return new BattleState(map, armies, [TestData.Unit()], locations: [Castle, Village], castleOwners: owner is { } army ? ImmutableDictionary<int, int>.Empty.Add(Castle.Id, army) : []);
    }
}
