using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

/// <summary>Where the button that looks for units with something left to do takes the cursor.</summary>
public sealed class ReadyStopsTests
{
    private const int Player = 0;
    private const int Foes = 1;
    private const int Home = 0;

    private static readonly Tile Gate = new(9, 2);
    private static readonly Tile Nowhere = new(11, 3);

    [Fact]
    public void GoesAroundInTheOrderTheyJoined()
    {
        // Not in the order of their places.
        var state = Battle(Unit(0, 5), Unit(2, 1), Unit(7, 3));

        Assert.Equal([5, 1, 3, 5], Columns(state, 4));
        Assert.Equal([3, 1, 5, 3], Columns(state, 4, step: -1));
    }

    [Fact]
    public void SkipsWhoCannotAct()
    {
        var state = Battle(
            Unit(0, 0) with { HasActed = true },
            Unit(1, 1),
            Unit(2, 2) with { Status = UnitStatus.Sleep, StatusTurnsLeft = 2 },
            Unit(3, 3) with { Army = Foes },
            Unit(4, 4));

        Assert.Equal([1, 4, 1], Columns(state, 3));
        Assert.Equal([4, 1, 4], Columns(state, 3, step: -1));
    }

    [Fact]
    public void TheOnlyOneLeftHasNoOther()
    {
        var alone = Battle(Unit(0, 0), Unit(1, 1) with { HasActed = true });

        Assert.False(ReadyStops.HasOther(alone, new Tile(0, 0)));
        Assert.True(ReadyStops.HasOther(alone, new Tile(1, 0)));
        Assert.True(ReadyStops.HasOther(Battle(Unit(0, 0), Unit(1, 1)), new Tile(0, 0)));
        Assert.False(ReadyStops.HasOther(Battle(Unit(0, 0) with { HasActed = true }), new Tile(1, 0)));
    }

    [Fact]
    public void GoesOnFromTheUnitUnderTheCursor()
    {
        var state = Battle(Unit(0, 0), Unit(1, 1) with { HasActed = true }, Unit(2, 2), Unit(3, 3) with { Army = Foes }, Unit(4, 4));

        // Also from one that has acted, but not from one of the enemy.
        Assert.Equal(new Tile(2, 0), ReadyStops.NextTo(state, new Tile(1, 0), 4, 1)?.Tile);
        Assert.Equal(new Tile(0, 0), ReadyStops.NextTo(state, new Tile(1, 0), 4, -1)?.Tile);
        Assert.Equal(new Tile(2, 0), ReadyStops.NextTo(state, new Tile(3, 0), 0, 1)?.Tile);
    }

    [Fact]
    public void GoesOnFromTheLastOneIfTheCursorIsOnNobody()
    {
        // The number 1 is no longer in the battle.
        var state = Battle(Unit(0, 0), Unit(2, 2), Unit(4, 4));

        Assert.Equal(new Tile(2, 0), ReadyStops.NextTo(state, Nowhere, 1, 1)?.Tile);
        Assert.Equal(new Tile(0, 0), ReadyStops.NextTo(state, Nowhere, 1, -1)?.Tile);
        Assert.Equal(new Tile(0, 0), ReadyStops.NextTo(state, Nowhere, 4, 1)?.Tile);
    }

    [Fact]
    public void StopsOnceAtTheCastleWithSomeoneReadyInside()
    {
        var state = Battle(Unit(0, 0), Inside(1), Inside(2), Unit(3, 3));

        Assert.Equal([0, 3, Gate.X, 0], Columns(state, 4));
        Assert.Equal([Gate.X, 3, 0, Gate.X], Columns(state, 4, step: -1));
        // Even if nobody is left on the map.
        Assert.Equal([Gate.X, Gate.X], Columns(Battle(Inside(1)), 2));
    }

    [Fact]
    public void DoesNotStopAtTheCastleForNothing()
    {
        var outside = Unit(0, 0);
        BattleState[] states =
        [
            Battle(outside, Inside(1) with { HasActed = true }),
            Battle(outside, Inside(1) with { Status = UnitStatus.Sleep, StatusTurnsLeft = 2 }),
            // The castle is no longer the player's.
            Battle(outside, Inside(1)).WithCastleOwner(Home, Foes),
        ];

        Assert.All(states, state => Assert.Equal([0, 0], Columns(state, 2)));
    }

    /// <summary>As in the original, which does not look at who is there.</summary>
    [Theory]
    [InlineData(Player)]
    [InlineData(Foes)]
    public void StopsAtTheCastleWithSomeoneAtTheGate(int army)
    {
        var state = Battle(Unit(0, 0), Unit(1, 1) with { Army = army, Position = Gate, HasActed = true }, Inside(2), Unit(3, 3));

        Assert.Equal([0, 3, Gate.X, 0], Columns(state, 4));
        Assert.Equal([Gate.X, 3, 0, Gate.X], Columns(state, 4, step: -1));
    }

    [Fact]
    public void GoesOnFromWhoWentIntoTheCastle()
    {
        var state = Battle(Unit(0, 0), Inside(1) with { HasActed = true }, Unit(2, 2));

        // The cursor stays at the gate.
        Assert.Equal(2, ReadyStops.NextTo(state, Gate, 1, 1)?.Id);
        Assert.Equal(0, ReadyStops.NextTo(state, Gate, 1, -1)?.Id);
    }

    [Fact]
    public void GoesOnFromTheCastleAfterTheCursorLeavesIt()
    {
        var state = Battle(Unit(0, 0), Inside(1), Unit(2, 2));

        Assert.Equal(0, ReadyStops.NextTo(state, Nowhere, ReadyStops.Castle, 1)?.Id);
        Assert.Equal(2, ReadyStops.NextTo(state, Nowhere, ReadyStops.Castle, -1)?.Id);
    }

    [Fact]
    public void ThereIsNowhereToGoWhenNobodyCanAct()
    {
        var state = Battle(Unit(0, 0) with { HasActed = true }, Inside(1) with { HasActed = true }, Unit(2, 2) with { Army = Foes });

        Assert.Null(ReadyStops.NextTo(state, Nowhere, null, 1));
        Assert.Null(ReadyStops.NextTo(state, new Tile(0, 0), 0, -1));
        Assert.Null(ReadyStops.NextTo(Battle(Unit(0, 0)).WithPhase(1, Foes), Nowhere, null, 1));
    }

    /// <summary>Goes from one to another, as the player does, and returns the column of each.</summary>
    private static int[] Columns(BattleState state, int count, int step = 1)
    {
        var (cursor, last) = (Nowhere, (int?)null);
        var columns = new int[count];
        for (var i = 0; i < count; i++)
        {
            var stop = ReadyStops.NextTo(state, cursor, last, step)!.Value;
            (last, cursor) = (stop.Id, stop.Tile);
            columns[i] = cursor.X;
        }

        return columns;
    }

    private static BattleUnit Unit(int id, int column) => TestData.Unit(id) with { Position = new Tile(column, 0) };

    private static BattleUnit Inside(int id) => TestData.Unit(id) with { InsideCastle = Home, Position = Gate };

    private static BattleState Battle(params BattleUnit[] units) => new BattleState(
        new BattleMap([.. Enumerable.Range(0, 4).Select(_ => new int[12])]),
        [
            new(null, Home, [Allegiance.Own, Allegiance.Enemy]),
            new(null, null, [Allegiance.Enemy, Allegiance.Own]),
        ],
        units,
        [new(Home, LocationKind.Castle, "城", Gate.X, Gate.Y - BattleState.GateDistance)]).WithPhase(1, Player);
}
