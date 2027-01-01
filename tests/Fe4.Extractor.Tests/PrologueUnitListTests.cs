using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Extractor.Tests;

/// <summary>The list of units with the real data. What it has to say is what the original shows in Mesen in the first turn.</summary>
public sealed class PrologueUnitListTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    // aItemTypeSortRanks: what the original gives to each item when it sorts them, from the highest.
    private const int ItemRanks = 0x89C66E;

    /// <summary>The game works out this order, so that it does not need the table.</summary>
    [Fact]
    public void WeaponsGoInTheOrderOfTheRom()
    {
        // The only ones that can be equipped. A drained tome or a staff cannot.
        var weapons = fixture.Data.Items
            .Where(item => item.EquipmentType == EquipmentType.Weapon && !(item.Durability == 0 && item.Weapon!.Type >= WeaponType.Fire)).ToArray();

        Assert.Equal(3, weapons.Count(item => item is { Durability: 0, Rank: WeaponRank.Holy }));
        Assert.Equal(
            weapons.OrderByDescending(item => fixture.Original.Byte(ItemRanks + item.Id)).Select(item => item.Id),
            weapons.OrderBy(item => UnitList.PlaceOf(item, fixture.Data.Items)).Select(item => item.Id));
    }

    [Fact]
    public void TheFirstTurnSaysWhatTheOriginalSays()
    {
        var forecaster = new BattleForecaster(fixture.Combat, fixture.Terrain, fixture.HolyBlood, fixture.Data.Items);
        var list = UnitList.Of(fixture.PrologueStart, forecaster, fixture.HolyBlood, fixture.Data.Items);

        // Class, level, experience and HP; weapon, might, hit and avoid; stats; movement, gold and who it can talk to.
        Assert.Equal(
            [
                "ロードナイト 5 0 35/35 | はがねの剣 24 102 25 | 14 0 11 12 7 9 3 | 9 5000 -",
                "ソシアルナイト 3 0 33/33 | はがねの剣 21 94 14 | 11 0 7 8 4 8 0 | 8 2000 -",
                "ソシアルナイト 2 0 32/32 | てつの剣 15 98 18 | 9 0 9 10 4 7 0 | 8 2000 -",
                "ソードアーマー 3 0 36/36 | てつの剣 19 90 5 | 13 0 5 4 3 13 0 | 5 2000 -",
            ],
            list.Rows.Select(row => $"{row.Unit.Class.JapaneseName} {row.Unit.Level} {row.Unit.Experience} {row.Unit.Hp}/{row.MaxHp} | "
                + $"{row.Sheet.Weapon?.JapaneseName} {row.Sheet.Numbers.Might} {row.Sheet.Numbers.Hit} {row.Sheet.Numbers.Avoid} | "
                + $"{row.Strength} {row.Magic} {row.Skill} {row.Speed} {row.Luck} {row.Defense} {row.Resistance} | "
                + $"{row.Movement} {row.Unit.Gold} {row.Sheet.TalkTargetId?.ToString() ?? "-"}"));
    }
}
