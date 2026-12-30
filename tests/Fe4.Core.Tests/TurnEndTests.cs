using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

/// <summary>Whether somebody is left to act in the player's turn.</summary>
public sealed class TurnEndTests
{
    private const int Foes = 1;
    private const int Home = 0;

    private static readonly Tile Gate = new(9, 2);
    private static readonly Tile Post = Gate with { Y = Gate.Y - BattleState.GateDistance };

    [Fact]
    public void WaitsForEveryoneOnTheMap()
    {
        Assert.True(TurnEnd.IsAnyoneLeft(Battle(Acted(0), Unit(1), Acted(2))));
        Assert.False(TurnEnd.IsAnyoneLeft(Battle(Acted(0), Acted(1), Acted(2))));
    }

    [Fact]
    public void DoesNotWaitForWhoCannotAct()
    {
        var asleep = Unit(1) with { Status = UnitStatus.Sleep, StatusTurnsLeft = 2 };
        var prisoner = Inside(2) with { Status = UnitStatus.Captive };

        Assert.False(TurnEnd.IsAnyoneLeft(Battle(Acted(0), asleep, prisoner, Unit(3) with { Army = Foes })));
    }

    [Fact]
    public void WaitsForWhoIsInsideTheHomeCastle()
    {
        Assert.True(TurnEnd.IsAnyoneLeft(Battle(Acted(0), Inside(1))));
        // They can use the town even if they cannot go out.
        Assert.True(TurnEnd.IsAnyoneLeft(Battle(Acted(0) with { Position = Gate }, Inside(1))));
        Assert.True(TurnEnd.IsAnyoneLeft(Battle(Acted(0), Inside(1) with { Status = UnitStatus.Silence, StatusTurnsLeft = 2 })));

        Assert.False(TurnEnd.IsAnyoneLeft(Battle(Acted(0), Inside(1) with { HasActed = true })));
        Assert.False(TurnEnd.IsAnyoneLeft(Battle(Acted(0), Inside(1) with { Status = UnitStatus.Sleep, StatusTurnsLeft = 2 })));
    }

    [Fact]
    public void DoesNotWaitForWhoGuardsACastle()
    {
        var guard = Unit(1) with { Position = Post };

        Assert.False(TurnEnd.IsAnyoneLeft(Battle(Acted(0), guard)));
        Assert.True(TurnEnd.IsAnyoneLeft(Battle(Acted(0), guard, Inside(2))));
        // At the gate they are not on guard, nor on the tile of a castle of the enemy.
        Assert.True(TurnEnd.IsAnyoneLeft(Battle(Acted(0), guard with { Position = Gate })));
        Assert.True(TurnEnd.IsAnyoneLeft(Battle(Acted(0), guard).WithCastleOwner(Home, Foes)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void WaitsForTheSecondMove(int movement)
    {
        Assert.True(TurnEnd.IsAnyoneLeft(Battle(Acted(0), Unit(1) with { CantoMovement = movement })));
        // Also for that of a guard.
        Assert.True(TurnEnd.IsAnyoneLeft(Battle(Acted(0), Unit(1) with { Position = Post, CantoMovement = movement })));
    }

    [Fact]
    public void WaitsForWhoHasToLeaveTheGateEvenAsleep()
    {
        var stopped = Unit(1) with
        {
            Position = Gate,
            Status = UnitStatus.Sleep,
            StatusTurnsLeft = 2,
            MustLeaveGate = true,
            CantoMovement = 0,
        };

        Assert.True(TurnEnd.IsAnyoneLeft(Battle(Acted(0), stopped)));
    }

    private static BattleUnit Unit(int id) => TestData.Unit(id) with { Position = new Tile(id, 0) };

    private static BattleUnit Acted(int id) => Unit(id) with { HasActed = true };

    private static BattleUnit Inside(int id) => Unit(id) with { InsideCastle = Home, Position = Gate };

    private static BattleState Battle(params BattleUnit[] units) => new BattleState(
        new BattleMap([.. Enumerable.Range(0, 4).Select(_ => new int[12])]),
        [
            new(null, Home, [Allegiance.Own, Allegiance.Enemy]),
            new(null, null, [Allegiance.Enemy, Allegiance.Own]),
        ],
        units,
        [new(Home, LocationKind.Castle, "城", Post.X, Post.Y)]).WithPhase(1, ChapterData.PlayerArmy);
}
