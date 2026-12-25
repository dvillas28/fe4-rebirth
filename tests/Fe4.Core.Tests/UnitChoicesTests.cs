using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

/// <summary>Unit 0 is the player's, in the middle of a plain of 13 by 13 tiles where each costs a point.</summary>
public sealed class UnitChoicesTests
{
    private const int Player = 0;
    private const int Foes = 1;
    private const int Friends = 2;
    private const int Side = 13;
    private const int Plains = 1;
    private const int Wall = 9;

    private static readonly Tile Center = new(6, 6);
    private static readonly ItemData Sword = TestData.Weapon(id: 1);
    private static readonly ItemData Bow = TestData.Weapon(id: 2, minRange: 2, maxRange: 2);
    private static readonly ItemData Javelin = TestData.Weapon(id: 3, maxRange: 2);
    private static readonly ItemData Tome = TestData.Weapon(id: 4, maxRange: 10);
    private static readonly ItemData Unusable = TestData.Weapon(id: 5, type: WeaponType.Axe);

    [Fact]
    public void AttacksWhomeverIsInReach()
    {
        var state = State(
            Unit(0, Player, Center, Sword),
            Unit(1, Foes, new Tile(6, 5)),
            Unit(2, Foes, new Tile(6, 4)),
            Unit(3, Friends, new Tile(7, 6)));

        Assert.Equal([new(Center, 0, 1, false)], Choices(state).AttacksFrom(Center));
        Assert.Equal([new(new Tile(5, 4), 0, 2, false)], Choices(state).AttacksFrom(new Tile(5, 4)));
        Assert.Empty(Choices(state).AttacksFrom(new Tile(2, 6)));
    }

    [Fact]
    public void EquippedWeaponComesFirstAndUnusableOnesAreLeftOut()
    {
        var unit = Unit(0, Player, Center, Unusable, Sword, Javelin) with { EquippedSlot = 2 };

        var attacks = Choices(State(unit, Unit(1, Foes, new Tile(6, 5)))).AttacksFrom(Center);

        Assert.Equal([2, 1], attacks.Select(attack => attack.Slot));
    }

    [Fact]
    public void NearTargetsGoClockwiseFromAbove()
    {
        // In the order of the original.
        (int X, int Y)[] around =
            [(0, -2), (0, -1), (1, -1), (2, 0), (1, 0), (1, 1), (0, 2), (0, 1), (-1, 1), (-2, 0), (-1, 0), (-1, -1)];
        var foes = around.Select((offset, i) => Unit(i + 1, Foes, new Tile(6 + offset.X, 6 + offset.Y)));

        var attacks = Choices(State([Unit(0, Player, Center, Javelin), .. foes.Reverse()])).AttacksFrom(Center);

        Assert.Equal(Enumerable.Range(1, 12), attacks.Select(attack => attack.TargetId));
    }

    [Fact]
    public void FarTargetsGoRowByRow()
    {
        var state = State(
            Unit(0, Player, Center, Tome),
            Unit(1, Foes, new Tile(6, 7)),
            Unit(2, Foes, new Tile(9, 5)),
            Unit(3, Foes, new Tile(3, 5)));

        Assert.Equal([3, 2, 1], Choices(state).AttacksFrom(Center).Select(attack => attack.TargetId));
    }

    [Fact]
    public void AttacksFromTheTileThatTakesTheLeastMovement()
    {
        var state = State(Unit(0, Player, Center, Sword, Bow), Unit(1, Foes, new Tile(10, 6)));

        Assert.Equal(
            [new(new Tile(8, 6), 1, 1, false), new(new Tile(9, 6), 0, 1, false)],
            Choices(state).AttacksOn(1));
    }

    [Fact]
    public void EquippedWeaponComesFirstIfItTakesTheSameMovement()
    {
        var unit = Unit(0, Player, Center, Sword, Unusable, Sword) with { EquippedSlot = 2 };

        var attacks = Choices(State(unit, Unit(1, Foes, new Tile(10, 6)))).AttacksOn(1);

        Assert.Equal([2, 0], attacks.Select(attack => attack.Slot));
    }

    [Fact]
    public void TheNearestTileInMovementMayNotBeTheNearestInSteps()
    {
        // The tile before the enemy takes 7 points by itself.
        var state = State(
            tile => tile == new Tile(8, 6) ? 7 : Plains, Unit(0, Player, Center, Sword), Unit(1, Foes, new Tile(9, 6)));

        var attack = Assert.Single(Choices(state).AttacksOn(1));

        Assert.Equal(1, Math.Abs(attack.Destination.X - 9) + Math.Abs(attack.Destination.Y - 6));
        Assert.NotEqual(new Tile(8, 6), attack.Destination);
    }

    [Fact]
    public void NobodyIsReachedThroughWalls()
    {
        var state = State(tile => tile.X == 8 ? Wall : Plains, Unit(0, Player, Center, Sword), Unit(1, Foes, new Tile(9, 6)));

        Assert.Empty(Choices(state).AttacksOn(1));
    }

    [Fact]
    public void GuardIsAssaultedFromTheGateUnlessTheWeaponReaches()
    {
        // Castle 1, of the enemy, is at (6, 2). Its gate is two tiles below.
        var state = State(Unit(0, Player, Center, Sword, Javelin), Unit(1, Foes, new Tile(6, 2)));

        Assert.Equal(
            [new(new Tile(6, 4), 0, 1, true), new(new Tile(6, 4), 1, 1, true), new(new Tile(6, 4), 1, 1, false)],
            Choices(state).AttacksFrom(new Tile(6, 4)));
        Assert.All(
            Choices(state).AttacksOn(1),
            attack => Assert.Equal(attack.Slot == 0 && attack.Destination == new Tile(6, 4), attack.IsAssault));
    }

    [Fact]
    public void CannotWaitOnTheGateOfItsHomeCastle()
    {
        // Castle 0, of the player, is at (3, 7).
        var gate = new Tile(3, 9);
        var choices = Choices(State(Unit(0, Player, Center, Sword), Unit(1, Foes, new Tile(3, 10))));

        Assert.True(choices.CanEndAt(gate));
        Assert.False(choices.CanWaitAt(gate));
        Assert.Equal([PlaceAction.Enter, PlaceAction.Guard], choices.PlaceActionsAt(gate));
        // It can attack from there, but it is not the first choice.
        Assert.Single(choices.AttacksFrom(gate));
        Assert.NotEqual(gate, Assert.Single(choices.AttacksOn(1)).Destination);
    }

    [Fact]
    public void AttacksFromTheGateOfItsHomeCastleIfThereIsNoOtherTile()
    {
        var gate = new Tile(3, 9);
        var foe = new Tile(3, 10);
        var state = State(
            tile => Math.Abs(tile.X - foe.X) + Math.Abs(tile.Y - foe.Y) == 1 && tile != gate ? Wall : Plains,
            Unit(0, Player, Center, Sword),
            Unit(1, Foes, foe));

        Assert.Equal(gate, Assert.Single(Choices(state).AttacksOn(1)).Destination);
    }

    [Fact]
    public void AfterAttackingItCanOnlyMove()
    {
        var unit = Unit(0, Player, Center, Sword) with { CantoMovement = 20 };
        var choices = Choices(State(unit, Unit(1, Foes, new Tile(6, 5))));

        Assert.True(choices.CanEndAt(new Tile(8, 6)));
        Assert.False(choices.CanEndAt(new Tile(9, 6)));
        Assert.Empty(choices.AttacksFrom(Center));
        Assert.Empty(choices.AttacksOn(1));
    }

    [Fact]
    public void OnlyWhoHasATurnCanAct()
    {
        var unit = Unit(0, Player, Center, Sword);
        var other = Unit(1, Player, new Tile(1, 1), Sword);

        Assert.True(UnitChoices.CanAct(State(unit, other), unit));
        AssertCannotAct(unit with { Army = Foes });
        AssertCannotAct(unit with { HasActed = true });
        AssertCannotAct(unit with { Status = UnitStatus.Sleep });
        AssertCannotAct(unit, other with { CantoMovement = 0 });

        static void AssertCannotAct(params BattleUnit[] units)
        {
            Assert.False(UnitChoices.CanAct(State(units), units[0]));
            Assert.Throws<ArgumentException>(() => Choices(State(units)));
        }
    }

    /// <summary>Tries every order there could be, and compares what the rules accept with the choices.</summary>
    [Fact]
    public void ChoicesAreTheOrdersThatTheRulesAccept()
    {
        var state = State(
            Unit(0, Player, Center, Sword, Bow, Unusable, Javelin),
            Unit(1, Foes, new Tile(6, 2)),
            Unit(2, Foes, new Tile(8, 7)),
            Unit(3, Friends, new Tile(5, 6)),
            Unit(4, Foes, new Tile(3, 10)));
        var choices = Choices(state);

        for (var y = 0; y < Side; y++)
        {
            for (var x = 0; x < Side; x++)
            {
                var tile = new Tile(x, y);
                Assert.Equal(IsAccepted(state, new WaitOrder(0, tile)), choices.CanWaitAt(tile));

                var accepted = from isAssault in new[] { true, false }
                               from slot in Enumerable.Range(0, 4)
                               from target in Enumerable.Range(1, 4)
                               where IsAccepted(state, new AttackOrder(0, tile, slot, target, isAssault))
                               select new AttackChoice(tile, slot, target, isAssault);
                Assert.Equal(accepted.ToHashSet(), choices.AttacksFrom(tile).ToHashSet());
            }
        }
    }

    private static bool IsAccepted(BattleState state, Order order)
    {
        try
        {
            new BattleRunner(
                TestData.Combat, TestData.Terrain, TestData.HolyBlood, [], new FixedNumbers(Enumerable.Repeat(99, 40).ToArray()))
                .Execute(state, order);
            return true;
        }
        catch (InvalidOrderException)
        {
            return false;
        }
    }

    private static UnitChoices Choices(BattleState state) => new(
        state,
        0,
        TestData.Terrain,
        TestData.HolyBlood,
        new BattleForecaster(TestData.Combat, TestData.Terrain, TestData.HolyBlood, []));

    private static BattleUnit Unit(int id, int army, Tile position, params ItemData[] items) => TestData.Unit(id, items) with
    {
        Army = army,
        Position = position,
        Hp = 40,
        PersonalStats = TestData.All(1) with { Hp = 40 },
        EquippedSlot = items.Length > 0 ? 0 : null,
    };

    private static BattleState State(params BattleUnit[] units) => State(_ => Plains, units);

    private static BattleState State(Func<Tile, int> terrainAt, params BattleUnit[] units)
    {
        ArmyData[] armies =
        [
            new("味方", 0, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied]),
            new("敵", 1, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy]),
            new("友", null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own]),
        ];
        var terrain = Enumerable.Range(0, Side)
            .Select(y => Enumerable.Range(0, Side).Select(x => terrainAt(new Tile(x, y))).ToArray())
            .ToArray();
        return new BattleState(
            new BattleMap(terrain),
            armies,
            units,
            [new(0, LocationKind.Castle, "城", 3, 7), new(1, LocationKind.Castle, "城", 6, 2)],
            turn: 1);
    }
}
