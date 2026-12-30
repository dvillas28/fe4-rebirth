using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

public sealed class BattleOnMapTests
{
    private const int Castle = 0;

    private static readonly Tile Gate = new(5, 5);

    private static readonly ArmyData[] Armies =
    [
        new("味方", Castle, [Allegiance.Own, Allegiance.Enemy]),
        new("敵", null, [Allegiance.Enemy, Allegiance.Own]),
    ];

    [Fact]
    public void WhoeverMovesIsWhereItsPathEnds()
    {
        Assert.Equal(new Tile(3, 1), After(new UnitMoved(0, [new(2, 1), new(3, 1)])).Unit(0).Position);
        Assert.Equal(new Tile(4, 4), After(new UnitPlaced(0, new Tile(4, 4))).Unit(0).Position);
    }

    [Fact]
    public void WhoeverGoesIntoACastleIsNotOnTheMapUntilItGoesOut()
    {
        var inside = After(new WentIntoCastle(0, Castle));
        Assert.Equal([1], inside.Units.Select(unit => unit.Id));
        Assert.Equal(Castle, inside.Unit(0).InsideCastle);

        var outside = BattleOnMap.After(inside, new WentOutOfCastle(0, Gate));
        Assert.Equal(0, outside.UnitAt(Gate)?.Id);
        Assert.Null(outside.Unit(0).InsideCastle);

        // Even if nobody has told that it goes out.
        var walked = BattleOnMap.After(inside, new UnitMoved(0, [new(5, 6)]));
        Assert.Equal(0, walked.UnitAt(new Tile(5, 6))?.Id);
    }

    [Fact]
    public void AMoveThatEndsWhereItBeganChangesNothing()
    {
        var state = Start();
        Assert.Same(state, BattleOnMap.After(state, new UnitMoved(0, [])));
    }

    [Theory]
    [InlineData(Defeat.Died)]
    [InlineData(Defeat.Captured)]
    [InlineData(Defeat.Escaped)]
    public void WhoeverFallsOrLeavesIsGone(Defeat outcome)
    {
        Assert.Equal([1], After(new UnitDefeated(0, 1, outcome)).AllUnits.Select(unit => unit.Id));
        Assert.Equal([1], After(new UnitLeft(0)).AllUnits.Select(unit => unit.Id));
    }

    [Fact]
    public void WhoeverArrivesIsOnTheMap()
    {
        var guest = TestData.Unit() with { Id = 7, Position = new Tile(4, 2) };
        Assert.Equal(7, After(new UnitArrived(guest, Walk: null)).UnitAt(new Tile(4, 2))?.Id);
    }

    [Fact]
    public void AStatusStartsAndEnds()
    {
        var asleep = After(new StatusInflicted(0, UnitStatus.Sleep, 3));
        Assert.Equal((UnitStatus.Sleep, 3), (asleep.Unit(0).Status, asleep.Unit(0).StatusTurnsLeft));

        var awake = BattleOnMap.After(asleep, new StatusEnded(0, UnitStatus.Sleep, 0));
        Assert.Equal((UnitStatus.Healthy, 0), (awake.Unit(0).Status, awake.Unit(0).StatusTurnsLeft));
    }

    [Fact]
    public void ACastleChangesHands() => Assert.Equal(1, After(new CastleTaken(0, Castle, 1)).CastleOwners[Castle]);

    [Fact]
    public void TheMapChanges() =>
        Assert.Equal(3, After(new MapChanged(new TileChange(2, 4, [[3]]))).Map.TerrainAt(new Tile(2, 4)));

    [Fact]
    public void WhatTheZoneDoesNotDependOnLeavesTheSameBattle()
    {
        var state = Start();
        Assert.Same(state, BattleOnMap.After(state, new Struck(0, 1, StrikeResult.Hit, 5)));
        Assert.Same(state, BattleOnMap.After(state, new ActionEnded(0)));
    }

    private static BattleState After(BattleEvent happened) => BattleOnMap.After(Start(), happened);

    private static BattleState Start() => new(
        BattleMap.From(new MapData(8, 8, Rows(1), Rows(0), [0, 1, 2, 3], new TileAnimation(1, 1, []))),
        Armies,
        [TestData.Unit() with { Id = 0, Position = new Tile(1, 1) }, TestData.Unit() with { Id = 1, Position = new Tile(6, 6), Army = 1 }],
        [new(Castle, LocationKind.Castle, "城", 5, 3)]);

    private static int[][] Rows(int value) => [.. Enumerable.Range(0, 8).Select(_ => Enumerable.Repeat(value, 8).ToArray())];
}
