using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class BattleSetupTests
{
    private const int Sword = 0;
    private const int Lance = 1;
    private const int SpeedRing = 50;

    private static readonly BattleMap Map = new([[3, 3]]);

    [Fact]
    public void InitialGroupKeepsTheLowFiveBitsOfTheMissingSlot()
    {
        var placement = new UnitPlacement(1, 0, 0, 0, false, 1, null);
        Assert.Equal(31, Assert.Single(Start(TestData.Character(), placement).Units).Formation);
    }

    [Fact]
    public void UnitStartsAsItsCharacterAndItsPlacementSay()
    {
        var character = TestData.Character() with
        {
            ItemIds = [Lance, Sword],
            ItemNumbers = [8, 3],
            Level = 4,
            PersonalStats = TestData.All(33),
        };

        var unit = Assert.Single(Start(character, new UnitPlacement(1, 1, 0, 0, true, 2, 3)).Units);

        Assert.Equal((0, 4, 33, 0, new Tile(1, 0)), (unit.Id, unit.Level, unit.Hp, unit.Army, unit.Position));
        Assert.Equal((true, 2, 3), (unit.IsLeader, unit.Ai, unit.Formation));
        Assert.Equal([Lance, Sword], unit.Inventory.Select(carried => carried.Item.Id));
        Assert.Equal([30, 50], unit.Inventory.Select(carried => carried.UsesLeft));
        Assert.Equal([8, 3], unit.Inventory.Select(carried => carried.Number));
        Assert.Equal((1, Sword), (unit.EquippedSlot, unit.EquippedWeapon?.Id));
    }

    [Theory]
    [InlineData(Sword, new[] { Sword })]
    [InlineData(SpeedRing, new[] { Sword, SpeedRing })]
    public void EnemyCarriesItsDropOnceAndNothingWearsOut(int drop, int[] expected)
    {
        var enemy = TestData.Character(kind: CharacterKind.Enemy) with { ItemIds = [Sword], DropItemId = drop, Level = 10 };

        var unit = Assert.Single(Start(enemy).Units);

        Assert.Equal(expected, unit.Inventory.Select(carried => carried.Item.Id));
        Assert.All(unit.Inventory, carried => Assert.Null(carried.UsesLeft));
        Assert.Equal(15, unit.Hp); // 10 and 50 % of 10.
    }

    [Fact]
    public void WhatCannotStartIsRejected()
    {
        var child = Assert.Throws<NotSupportedException>(() => Start(TestData.Character(kind: CharacterKind.Child)));
        Assert.Contains("M5", child.Message);

        var item = Assert.Throws<InvalidDataException>(() => Start(TestData.Character() with { ItemIds = [99] }));
        Assert.Contains("There is no item 99", item.Message);

        var character = Assert.Throws<InvalidDataException>(
            () => Start(TestData.Character(), new UnitPlacement(8, 0, 0, 0, false, null, null)));
        Assert.Contains("There is no character 8", character.Message);

        var map = Assert.Throws<InvalidDataException>(() => Start(TestData.Character(), map: new BattleMap([[3]])));
        Assert.Contains("needs a 2x1 map, but this one is 1x1", map.Message);
    }

    private static BattleState Start(CharacterData character, UnitPlacement? placement = null, BattleMap? map = null)
    {
        var data = new GameData(
            [character],
            [TestData.Class((WeaponType.Sword, WeaponRank.C))],
            [TestData.Weapon(Sword), TestData.Weapon(Lance, WeaponType.Lance, durability: 30), TestData.Ring(1, SpeedRing)]);
        var chapter = new ChapterData(
            2, 1, [new ArmyData("味方", null, [Allegiance.Own])], [],
            [placement ?? new UnitPlacement(1, 0, 0, 0, false, null, null)], []);
        return new BattleSetup(data, TestData.HolyBlood).Start(chapter, map ?? Map);
    }
}
