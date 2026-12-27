using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

public sealed class EquipOrderTests
{
    private const int Player = 0;
    private const int Foes = 1;
    private const int Home = 0;
    private const int Plains = 1;

    private static readonly Tile Castle = new(5, 1);
    private static readonly Tile Gate = new(5, 3);
    private static readonly Tile Field = new(1, 1);

    private static readonly ItemData Sword = Weapon(WeaponType.Sword);
    private static readonly ItemData Lance = Weapon(WeaponType.Lance);
    private static readonly ItemData Tome = Weapon(WeaponType.Fire);
    private static readonly ItemData Axe = Weapon(WeaponType.Axe);
    private static readonly ItemData Staff = Weapon(WeaponType.Staff);
    private static readonly ItemData Ring = TestData.Ring(statBonusId: 0);

    [Fact]
    public void ChoicesStartWithTheEquippedWeaponAndLeaveOutWhatCannotBeEquipped()
    {
        var unit = Unit(0, Player, Field, Ring, Sword, Axe, Tome, Staff, Lance) with { EquippedSlot = 5 };

        Assert.Equal([5, 1, 3], ChoicesOf(unit));
        Assert.Equal([1, 3, 5], ChoicesOf(unit with { EquippedSlot = null }));
        Assert.Equal([5, 1], ChoicesOf(unit with { Status = UnitStatus.Silence }));
    }

    [Fact]
    public void OneWeaponIsNothingToChooseFrom()
    {
        Assert.Empty(ChoicesOf(Unit(0, Player, Field, Sword, Axe, Ring)));
        Assert.Empty(ChoicesOf(Unit(0, Player, Field, Sword, Tome) with { Status = UnitStatus.Silence }));
        // Neither when it has it in its bag because the one it had was drained.
        Assert.Empty(ChoicesOf(Unit(0, Player, Field, Tome with { Durability = 0 }, Sword) with { EquippedSlot = null }));
        Assert.Empty(ChoicesOf(Unit(0, Player, Field)));
    }

    [Fact]
    public void EquippingChangesNothingElse()
    {
        var before = Started(Unit(0, Player, Field, Sword, Lance));

        var result = Execute(before, new EquipOrder(0, 1));

        Assert.Empty(result.Events);
        Assert.Equal(before.Unit(0) with { EquippedSlot = 1 }, result.State.Unit(0));
        Assert.True(result.State.CanSave);
        // It can go on with its turn, and change again.
        Assert.Equal(0, Execute(result.State, new EquipOrder(0, 0)).State.Unit(0).EquippedSlot);
        var waited = Execute(result.State, new WaitOrder(0, Field)).State.Unit(0);
        Assert.Equal((1, true), (waited.EquippedSlot, waited.HasActed));
    }

    [Fact]
    public void ChoosingTheSameWeaponLeavesTheBattleAsItWas()
    {
        var state = Started(Unit(0, Player, Field, Sword, Lance));

        Assert.Same(state, Execute(state, new EquipOrder(0, 0)).State);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void AnswersAnAttackWithTheChosenWeapon(int? chosen, int answer)
    {
        var state = Started(
            Unit(0, Player, Field, Sword, Lance) with { EquippedSlot = 1 },
            Unit(1, Foes, new Tile(1, 2), Sword));
        if (chosen is { } slot)
        {
            state = Execute(state, new EquipOrder(0, slot)).State;
        }

        state = Execute(state, new WaitOrder(0, Field)).State;
        state = Execute(state, new EndPhaseOrder()).State;
        var fought = Execute(state, new AttackOrder(1, new Tile(1, 2), 0, 0));

        var forecast = Assert.Single(fought.Events.OfType<FightStarted>()).Forecast;
        Assert.Equal(answer, forecast.Defender.WeaponSlot);
        // Only what it answers with wears out.
        Assert.Equal(
            [answer == 0 ? 49 : 50, answer == 1 ? 49 : 50],
            fought.State.Unit(0).Inventory.Select(item => item.UsesLeft!.Value));
    }

    [Fact]
    public void WhoIsInItsSecondMoveOrAtTheGateCanChangeAndStillHasToEnd()
    {
        var rider = Unit(0, Player, Field, Sword, Lance) with { CantoMovement = 20 };
        var stopped = Unit(0, Player, Gate, Sword, Lance) with { CantoMovement = 0, MustLeaveGate = true };
        var other = Unit(1, Player, new Tile(3, 3), Sword, Lance);

        Assert.Equal(rider with { EquippedSlot = 1 }, Execute(Started(rider, other), new EquipOrder(0, 1)).State.Unit(0));
        Assert.Equal(stopped with { EquippedSlot = 1 }, Execute(Started(stopped, other), new EquipOrder(0, 1)).State.Unit(0));
        AssertInvalid("second move first", Started(rider, other), new EquipOrder(1, 1));
        AssertInvalid("must go in or guard", Started(stopped, other), new EquipOrder(1, 1));
    }

    [Fact]
    public void WhoGuardsOrIsInsideCanChangeAndStaysThere()
    {
        var guard = Unit(0, Player, Castle, Sword, Lance);
        var inside = Unit(1, Player, Gate, Sword, Lance) with { InsideCastle = Home };
        var state = Started(guard, inside);

        Assert.Equal(guard with { EquippedSlot = 1 }, Execute(state, new EquipOrder(0, 1)).State.Unit(0));
        Assert.Equal(inside with { EquippedSlot = 1 }, Execute(state, new EquipOrder(1, 1)).State.Unit(1));

        // With someone at the gate it can still guard, but not if someone already does.
        var atGate = Unit(2, Player, Gate, Sword);
        Assert.Equal(1, Execute(Started(inside, atGate), new EquipOrder(1, 1)).State.Unit(1).EquippedSlot);
        AssertInvalid("both places are taken", Started(guard, inside, atGate), new EquipOrder(1, 1));
    }

    [Fact]
    public void InvalidOrdersAreRejected()
    {
        var unit = Unit(0, Player, Field, Sword, Lance, Axe, Tome);
        var foe = Unit(1, Foes, new Tile(3, 3), Sword, Lance);

        AssertInvalid("place -1", Started(unit), new EquipOrder(0, -1));
        AssertInvalid("place 4", Started(unit), new EquipOrder(0, 4));
        AssertInvalid("place 2", Started(unit), new EquipOrder(0, 2));
        AssertInvalid("place 3", Started(unit with { Status = UnitStatus.Silence }), new EquipOrder(0, 3));
        AssertInvalid("another one to choose from", Started(Unit(0, Player, Field, Sword)), new EquipOrder(0, 0));
        AssertInvalid("no unit 7", Started(unit), new EquipOrder(7, 0));
        AssertInvalid("already acted", Started(unit with { HasActed = true }), new EquipOrder(0, 1));
        AssertInvalid("asleep", Started(unit with { Status = UnitStatus.Sleep }), new EquipOrder(0, 1));
        AssertInvalid("belongs to army 1", Started(unit, foe), new EquipOrder(1, 1));
        AssertInvalid("not the player's", Started(unit, foe).WithPhase(turn: 1, army: Foes), new EquipOrder(1, 1));
    }

    private static void AssertInvalid(string problem, BattleState state, Order order) =>
        Assert.Contains(problem, Assert.Throws<InvalidOrderException>(() => Execute(state, order)).Message);

    private static ImmutableArray<int> ChoicesOf(BattleUnit unit) => Equipment.ChoicesOf(unit, TestData.HolyBlood);

    /// <summary>Every strike hits, and none does anything else.</summary>
    private static OrderResult Execute(BattleState state, Order order) =>
        new BattleRunner(TestData.Combat, TestData.Terrain, TestData.HolyBlood, [], new AlwaysTheSame()).Execute(state, order);

    private static BattleState Started(params BattleUnit[] units) => new BattleState(
        new BattleMap([.. Enumerable.Range(0, 5).Select(_ => Enumerable.Repeat(Plains, 7).ToArray())]),
        [
            new("味方", Home, [Allegiance.Own, Allegiance.Enemy]),
            new("敵", null, [Allegiance.Enemy, Allegiance.Own]),
        ],
        units,
        [new LocationData(Home, LocationKind.Castle, "城", Castle.X, Castle.Y)]).WithPhase(turn: 1, army: Player);

    private static BattleUnit Unit(int id, int army, Tile position, params ItemData[] items) => TestData.Unit(id, items) with
    {
        Character = TestData.Character(90 + id),
        Class = TestData.Class(
            (WeaponType.Sword, WeaponRank.A), (WeaponType.Lance, WeaponRank.A), (WeaponType.Fire, WeaponRank.A),
            (WeaponType.Staff, WeaponRank.A)),
        PersonalStats = TestData.All(1) with { Hp = 60 },
        Hp = 60,
        Army = army,
        Position = position,
        EquippedSlot = items.Length > 0 ? 0 : null,
    };

    private static ItemData Weapon(WeaponType type)
    {
        var item = TestData.Weapon(type: type);
        return item with { Weapon = item.Weapon! with { Might = 5, Accuracy = 100 } };
    }

    private sealed class AlwaysTheSame : IRandomNumbers
    {
        public int Next() => 50;
    }
}
