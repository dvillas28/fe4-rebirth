using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Core.Tests;

public sealed class UnitStatsTests
{
    [Theory]
    [InlineData(35, 35)]
    [InlineData(80, 80)]
    [InlineData(81, 80)]
    public void OwnHpDoesNotAddTheClassAndHasALimit(int own, int expected) =>
        Assert.Equal(expected, UnitStats.MaxHp(Character(5, own), Class(40, 100)));

    [Theory]
    [InlineData(35, 100, 10, 45)]
    [InlineData(35, 70, 5, 38)] // 3.5 more, rounded down.
    [InlineData(35, 90, 1, 35)]
    [InlineData(70, 100, 20, 90)]
    public void HpOfOthersGrowsWithTheLevel(int hp, int growth, int level, int expected) =>
        Assert.Equal(expected, UnitStats.MaxHp(Character(level, null), Class(hp, growth)));

    public static TheoryData<string, Func<BattleUnit, StatValue>, Func<Stats, int, Stats>, int> CombatStats => new()
    {
        { "strength", unit => UnitStats.Strength(unit, TestData.HolyBlood), (stats, value) => stats with { Strength = value }, 3 },
        { "magic", unit => UnitStats.Magic(unit, TestData.HolyBlood), (stats, value) => stats with { Magic = value }, 2 },
        { "skill", unit => UnitStats.Skill(unit, TestData.HolyBlood), (stats, value) => stats with { Skill = value }, 7 },
        { "speed", unit => UnitStats.Speed(unit, TestData.HolyBlood), (stats, value) => stats with { Speed = value }, 1 },
        { "defense", unit => UnitStats.Defense(unit, TestData.HolyBlood), (stats, value) => stats with { Defense = value }, 4 },
        { "resistance", unit => UnitStats.Resistance(unit, TestData.HolyBlood), (stats, value) => stats with { Resistance = value }, 5 },
    };

    [Theory]
    [MemberData(nameof(CombatStats), DisableDiscoveryEnumeration = true)]
    public void ClassAndOwnStatsAddUpToThirty(
        string name, Func<BattleUnit, StatValue> read, Func<Stats, int, Stats> with, int ring)
    {
        // Every other stat is 0, so reading the wrong one shows.
        StatValue Read(int own) => read(TestData.Unit(0, TestData.Ring(ring)) with
        {
            Class = TestData.Class() with { BaseStats = with(TestData.Zero, 20) },
            PersonalStats = with(TestData.Zero, own),
        });

        Assert.Equal((name, new StatValue(24, 5)), (name, Read(4)));
        Assert.Equal((name, new StatValue(30, 5)), (name, Read(10)));
        Assert.Equal((name, new StatValue(30, 5)), (name, Read(11)));
        Assert.Equal(35, Read(11).Total);
    }

    [Theory]
    [MemberData(nameof(CombatStats), DisableDiscoveryEnumeration = true)]
    public void GenericEnemiesGrowWithTheLevelWithoutLimit(
        string name, Func<BattleUnit, StatValue> read, Func<Stats, int, Stats> with, int ring)
    {
        StatValue Read(int level) => read(TestData.Unit() with
        {
            Class = TestData.Class() with { BaseStats = with(TestData.Zero, 20), Growths = with(TestData.Zero, 70) },
            PersonalStats = null,
            Level = level,
        });

        Assert.InRange(ring, 1, 7);
        Assert.Equal((name, new StatValue(23, 0)), (name, Read(5))); // 3.5 more, rounded down.
        Assert.Equal((name, new StatValue(41, 0)), (name, Read(30)));
    }

    [Theory]
    [MemberData(nameof(CombatStats), DisableDiscoveryEnumeration = true)]
    public void EachRingRaisesOnlyItsStat(
        string name, Func<BattleUnit, StatValue> read, Func<Stats, int, Stats> with, int ring)
    {
        Assert.NotNull(with);
        var raised = Enumerable.Range(1, 7).Where(id => read(TestData.Unit(0, TestData.Ring(id))).Bonus != 0);

        Assert.Equal((name, ring), (name, Assert.Single(raised)));
    }

    [Fact]
    public void EqualRingsCountOnce()
    {
        var unit = TestData.Unit(0, TestData.Ring(3), TestData.Ring(3), TestData.Ring(6), TestData.Ring(6));

        Assert.Equal(5, UnitStats.Strength(unit, TestData.HolyBlood).Bonus);
        Assert.Equal(new StatValue(6, 3), UnitStats.Movement(unit));
    }

    [Fact]
    public void WeaponBonusesNeedTheWeaponEquipped()
    {
        // The fifth bloodline, Od, adds 5 to everything in the made up table.
        var unit = TestData.Unit(0, TestData.Weapon(statBonusId: 5), TestData.Ring(1));

        Assert.Equal(5, UnitStats.Speed(unit, TestData.HolyBlood).Bonus);
        Assert.Equal(10, UnitStats.Speed(unit with { EquippedSlot = 0 }, TestData.HolyBlood).Bonus);
        Assert.Equal(5, UnitStats.Magic(unit with { EquippedSlot = 0 }, TestData.HolyBlood).Bonus);
        Assert.Equal(0, UnitStats.Movement(unit with { EquippedSlot = 0 }).Bonus);
    }

    [Theory]
    [InlineData(14, 7, 0)]
    [InlineData(15, 0, 7)]
    public void ShieldAndBarrierSwordsProtect(int statBonusId, int defense, int resistance)
    {
        var unit = TestData.Unit(0, TestData.Weapon(statBonusId: statBonusId)) with { EquippedSlot = 0 };

        Assert.Equal(defense, UnitStats.Defense(unit, TestData.HolyBlood).Bonus);
        Assert.Equal(resistance, UnitStats.Resistance(unit, TestData.HolyBlood).Bonus);
        Assert.Equal(0, UnitStats.Strength(unit, TestData.HolyBlood).Bonus);
    }

    [Fact]
    public void OnlyUnitsWithStatsOfTheirOwnHaveLuck()
    {
        Assert.Equal(1, UnitStats.Luck(TestData.Unit()));
        Assert.Null(UnitStats.Luck(TestData.Unit() with { PersonalStats = null }));
    }

    [Fact]
    public void MaxHpFollowsTheUnitAndNotItsCharacter()
    {
        var unit = TestData.Unit() with { PersonalStats = TestData.All(40), Level = 9 };

        Assert.Equal(40, UnitStats.MaxHp(unit));
        Assert.Equal(14, UnitStats.MaxHp(unit with { PersonalStats = null })); // 10 and 50 % of 9.
    }

    private static CharacterData Character(int level, int? hp) => new()
    {
        Id = 1,
        Kind = hp is null ? CharacterKind.Enemy : CharacterKind.Static,
        JapaneseName = "人",
        ClassId = 0,
        Level = level,
        Gender = Gender.Male,
        ItemIds = [],
        PersonalStats = hp is { } value ? OnlyHp(value) : null,
    };

    private static ClassData Class(int hp, int growth) => new()
    {
        Id = 0,
        JapaneseName = "職",
        PromotionLevel = 20,
        BaseStats = OnlyHp(hp),
        Growths = OnlyHp(growth),
        WeaponRanks = new Dictionary<WeaponType, WeaponRank>(),
        Movement = 6,
        MovementType = default,
        TerrainAvoidTable = 0,
        Skills = [],
        RawMoney = 0,
    };

    private static Stats OnlyHp(int hp) => new(hp, 0, 0, 0, 0, 0, 0, 0);
}
