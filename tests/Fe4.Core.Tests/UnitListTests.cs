using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

public sealed class UnitListTests
{
    [Fact]
    public void ItHasThePlayersUnitsInTheOrderInWhichTheyJoined()
    {
        var state = State(
            Unit(5), Unit(1), Unit(2) with { Army = 1 }, Unit(3) with { Status = UnitStatus.Captive }, Unit(4) with { InsideCastle = 0 },
            Unit(6) with { HasActed = true }, Unit(7) with { Army = 2 }, Unit(8) with { Status = UnitStatus.Sleep });

        Assert.Equal([1, 4, 5, 6, 8], Ids(List(state)));
        Assert.Empty(List(State(Unit(0) with { Army = 1 })).Rows);
    }

    [Fact]
    public void ItSaysTheSameAsTheSheet()
    {
        var unit = Unit(1, TestData.Weapon(), TestData.Ring(3)) with { EquippedSlot = 0, TalkTargetId = 1, Hp = 7 };
        var state = State(Unit(0), unit);

        var row = List(state).Rows[1];

        var sheet = UnitSheet.Of(state, 1, Forecaster, TestData.HolyBlood);
        Assert.Equal((sheet.Numbers, sheet.Weapon, sheet.TalkTargetId), (row.Sheet.Numbers, row.Sheet.Weapon, row.Sheet.TalkTargetId));
        Assert.Equal(1, row.Sheet.TalkTargetId);
        // With what its ring adds.
        Assert.Equal(UnitStats.Strength(unit, TestData.HolyBlood).Total, row.Strength);
        Assert.Equal(row.Magic + 5, row.Strength);
        Assert.Equal((7, UnitStats.MaxHp(unit), UnitStats.Movement(unit).Total), (row.Unit.Hp, row.MaxHp, row.Movement));
        Assert.Equal(UnitStats.Luck(unit), row.Luck);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(89, false)]
    [InlineData(90, true)]
    [InlineData(99, true)]
    public void ItTellsWhoIsNearALevel(int experience, bool isNear) =>
        Assert.Equal(isNear, List(State(Unit(0) with { Experience = experience })).Rows[0].IsNearLevel);

    [Fact]
    public void NumbersGoFromTheHighestAndEqualsStayAsTheyWere()
    {
        var list = List(State(Unit(0) with { Gold = 5 }, Unit(1) with { Gold = 9 }, Unit(2) with { Gold = 5 }, Unit(3) with { Gold = 1 }));

        Assert.Equal([1, 0, 2, 3], Ids(Sorted(list, new(UnitListKey.Gold))));
        // Backwards, equals are not turned around.
        Assert.Equal([3, 0, 2, 1], Ids(Sorted(list, new(UnitListKey.Gold, IsReversed: true))));
        var backwards = Sorted(list, new(UnitListKey.Joined, IsReversed: true));
        Assert.Equal([3, 2, 1, 0], Ids(backwards));
        Assert.Equal([1, 2, 0, 3], Ids(Sorted(backwards, new(UnitListKey.Gold))));
    }

    [Fact]
    public void TheSameLevelGoesByExperience()
    {
        var list = List(State(
            Unit(0) with { Level = 2, Experience = 10 }, Unit(1) with { Level = 3 }, Unit(2) with { Level = 2, Experience = 50 }));

        Assert.Equal([1, 2, 0], Ids(Sorted(list, new(UnitListKey.Level))));
        Assert.Equal([0, 2, 1], Ids(Sorted(list, new(UnitListKey.Level, IsReversed: true))));
        Assert.Equal(new UnitListSort(UnitListKey.Level), Sorted(list, new(UnitListKey.Level)).Sort);
    }

    [Fact]
    public void WhatIsNotANumberHasItsOwnOrder()
    {
        var sword = TestData.Weapon(4);
        var list = List(State(
            Unit(0),
            Unit(1, TestData.Weapon(9)) with { EquippedSlot = 0, Class = TestData.Class((WeaponType.Sword, WeaponRank.C)) with { Id = 7 } },
            Unit(2, sword) with { EquippedSlot = 0, TalkTargetId = 1, Class = TestData.Class((WeaponType.Sword, WeaponRank.B)) with { Id = 3 } },
            Unit(3) with
            {
                Character = TestData.Character(20) with { HolyBlood = [new HolyBlood(HolyBloodline.Baldr, IsMajor: true)] },
                Class = TestData.Class((WeaponType.Sword, WeaponRank.B)) with { Id = 5 },
            },
            Unit(4) with { Class = TestData.Class() with { Id = 9 } }));

        // First the lowest number, and last who has nothing.
        Assert.Equal([0, 2, 3, 1, 4], Ids(Sorted(list, new(UnitListKey.Class))));
        Assert.Equal([2, 1, 0, 3, 4], Ids(Sorted(list, new(UnitListKey.Weapon))));
        Assert.Equal(2, Ids(Sorted(list, new(UnitListKey.TalkTarget)))[0]);
        Assert.Equal(2, Ids(Sorted(list, new(UnitListKey.TalkTarget, IsReversed: true)))[^1]);
        // The star, A, B, C and none.
        Assert.Equal([3, 0, 2, 1, 4], Ids(Sorted(list, new(UnitListKey.Rank, WeaponType.Sword))));
        Assert.Equal([0, 1, 2, 3, 4], Ids(Sorted(list, new(UnitListKey.Rank, WeaponType.Bow))));
    }

    [Fact]
    public void EveryColumnCanBeSorted()
    {
        var list = List(State(Unit(0), Unit(1)));

        Assert.All(Enum.GetValues<UnitListKey>(), key =>
            Assert.Equal([0, 1], Ids(Sorted(list, new(key, key == UnitListKey.Rank ? WeaponType.Dark : null))).Order()));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sorted(list, new(UnitListKey.Rank)));
    }

    [Fact]
    public void ItOpensAgainAsItWasWithWhatIsNew()
    {
        var before = Sorted(List(State(Unit(0) with { Gold = 1 }, Unit(1) with { Gold = 2 }, Unit(2) with { Gold = 2 })), new(UnitListKey.Joined, IsReversed: true));
        before = Sorted(before, new(UnitListKey.Gold));
        Assert.Equal([2, 1, 0], Ids(before));

        // One has spent its gold, another has left and there is a new one, which goes after its equals.
        var after = List(State(Unit(0) with { Gold = 2 }, Unit(2) with { Gold = 0 }, Unit(3) with { Gold = 2 }), before);

        Assert.Equal([0, 3, 2], Ids(after));
        Assert.Equal(before.Sort, after.Sort);
        Assert.Equal(2, after.Rows[0].Unit.Gold);
    }

    [Fact]
    public void ReopeningReadsTheNewLevelHealthEquipmentAndTalkTarget()
    {
        var unit = Unit(0, TestData.Weapon(1), TestData.Weapon(2)) with { EquippedSlot = 0, Level = 1, TalkTargetId = 5 };
        var other = Unit(1) with { Character = TestData.Character(5) };
        var before = List(State(unit, other));
        Assert.Equal(5, before.Rows[0].Sheet.TalkTargetId);
        var changed = unit with { EquippedSlot = 1, Hp = 3, Level = 2, Experience = 1 };
        var row = Assert.Single(List(State(changed), before).Rows);
        Assert.Equal((2, 1, 3), (row.Unit.Level, row.Unit.Experience, row.Unit.Hp));
        Assert.Equal(2, row.Sheet.Weapon?.Id);
        Assert.Null(row.Sheet.TalkTargetId);
        Assert.Equal(1, row.ArenaLevel);
    }

    [Fact]
    public void ABrokenHolyWeaponGoesBeforeTheOtherBrokenOnes()
    {
        ItemData[] items =
        [
            TestData.Weapon(1), TestData.Weapon(2, durability: 0), TestData.Weapon(3, durability: 0), TestData.Weapon(4, WeaponType.Lance),
            TestData.Weapon(9, rank: WeaponRank.Holy, durability: 0),
        ];

        Assert.Equal([1, 9, 2, 3, 4], items.OrderBy(item => UnitList.PlaceOf(item, items)).Select(item => item.Id));
    }

    private static readonly BattleForecaster Forecaster = new(TestData.Combat, TestData.Terrain, TestData.HolyBlood, []);

    private static UnitList List(BattleState state, UnitList? before = null) => UnitList.Of(state, Forecaster, TestData.HolyBlood, [], before);

    private static UnitList Sorted(UnitList list, UnitListSort sort) => list.SortedBy(sort, []);

    private static int[] Ids(UnitList list) => [.. list.Rows.Select(row => row.Unit.Id)];

    private static BattleUnit Unit(int id, params ItemData[] items) => TestData.Unit(id, items) with { Position = new Tile(id, 0) };

    /// <summary>The player's army is 0, its enemy is 1 and its ally is 2.</summary>
    private static BattleState State(params BattleUnit[] units)
    {
        ArmyData[] armies =
        [
            new(null, null, [Allegiance.Own, Allegiance.Enemy, Allegiance.Allied]),
            new(null, null, [Allegiance.Enemy, Allegiance.Own, Allegiance.Enemy]),
            new(null, null, [Allegiance.Allied, Allegiance.Enemy, Allegiance.Own]),
        ];
        return new BattleState(new BattleMap([new int[9], new int[9]]), armies, units);
    }
}
