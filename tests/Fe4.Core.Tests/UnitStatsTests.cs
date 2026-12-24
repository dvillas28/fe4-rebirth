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
