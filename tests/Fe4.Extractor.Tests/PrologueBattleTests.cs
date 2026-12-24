using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Extractor.Tests;

/// <summary>Starts the prologue with the real data. The expected values are the ones the original shows in Mesen.</summary>
public sealed class PrologueBattleTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    private const int Castle = 9;
    private const int Village = 18;

    [Theory]
    [InlineData(60, 13, 35, 14, 0, 11, 0, 12, 7, 9, 3)] // Sigurd
    [InlineData(33, 25, 60, 17, 0, 11, 5, 18, null, 16, 5)] // Gandolf, with a Skill Ring
    [InlineData(51, 14, 36, 5, 0, 0, 0, 7, null, 5, 0)] // A level 1 Barbarian
    public void StatsAreTheOriginals(
        int x, int y, int hp, int strength, int magic, int skill, int skillBonus, int speed, int? luck, int defense, int resistance)
    {
        var unit = Start().UnitAt(new Tile(x, y));
        Assert.NotNull(unit);
        var blood = fixture.HolyBlood;

        Assert.Equal((hp, hp), (unit.Hp, UnitStats.MaxHp(unit)));
        Assert.Equal(new StatValue(strength, 0), UnitStats.Strength(unit, blood));
        Assert.Equal(new StatValue(magic, 0), UnitStats.Magic(unit, blood));
        Assert.Equal(new StatValue(skill, skillBonus), UnitStats.Skill(unit, blood));
        Assert.Equal(new StatValue(speed, 0), UnitStats.Speed(unit, blood));
        Assert.Equal(luck, UnitStats.Luck(unit));
        Assert.Equal(new StatValue(defense, 0), UnitStats.Defense(unit, blood));
        Assert.Equal(new StatValue(resistance, 0), UnitStats.Resistance(unit, blood));
    }

    [Fact]
    public void EveryUnitStartsWithItsFirstWeaponEquipped()
    {
        var state = Start();

        Assert.Equal(37, state.Units.Length);
        Assert.All(state.Units, unit => Assert.Equal(0, unit.EquippedSlot));
        // Gandolf's ring is both among his items and what he drops, but he has only one.
        Assert.Equal([45, 121], state.UnitAt(new Tile(33, 25))!.Inventory.Select(carried => carried.Item.Id));
    }

    [Fact]
    public void SigurdHasTheStarInSwords()
    {
        var sigurd = Start().UnitAt(new Tile(60, 13))!;

        Assert.Equal(
            (WeaponRank.Holy, WeaponRank.B),
            (Rank(WeaponType.Sword), Rank(WeaponType.Lance)));

        WeaponRank Rank(WeaponType type) =>
            WeaponRanks.Of(sigurd.Class, sigurd.Character.HolyBlood, type, fixture.HolyBlood);
    }

    [Fact]
    public void CastlesAndVillagesAreOnTheirTerrain()
    {
        var map = Start().Map;

        Assert.Equal(8, fixture.Prologue.Locations.Length);
        Assert.All(fixture.Prologue.Locations, location => Assert.Equal(
            location.Kind == LocationKind.Castle ? Castle : Village,
            map.TerrainAt(new Tile(location.X, location.Y))));
    }

    private BattleState Start()
    {
        var map = BattleMap.From(fixture.Maps.Extract(chapter: 0).Data);
        return new BattleSetup(fixture.Data, fixture.HolyBlood).Start(fixture.Prologue, map);
    }
}
