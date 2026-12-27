using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Tests;

/// <summary>Made up rows for the tests of the rules.</summary>
internal static class TestData
{
    public static readonly Stats Zero = new(0, 0, 0, 0, 0, 0, 0, 0);

    /// <summary>Each bloodline has the item 100 more than its number, and all its weapon bonuses are its number plus 1.</summary>
    public static readonly HolyBloodData HolyBlood = new(
    [
        .. Enum.GetValues<HolyBloodline>().Select(bloodline => new BloodlineData(
            bloodline, WeaponTypeOf(bloodline), HolyItemOf(bloodline), Zero, All((int)bloodline + 1))),
    ]);

    /// <summary>
    /// The first eight terrains cost 7, 10, 20, 30, 40, 50, 60 and 70 to everyone, and the rest cannot be entered.
    /// </summary>
    public static readonly TerrainData Terrain = new(
        [.. Enumerable.Range(0, TerrainData.TerrainCount).Select(id => new TerrainInfo(id, "地"))],
        [7, 10, 20, 30, 40, 50, 60, 70],
        [
            .. Enumerable.Range(0, TerrainData.MovementTypeCount).Select(_ => Enumerable
                .Range(0, TerrainData.TerrainCount)
                .Select(id => id < TerrainData.MoveCostCount ? id : (int?)null)
                .ToArray()),
        ],
        [new int[TerrainData.TerrainCount], new int[TerrainData.TerrainCount]]);

    /// <summary>The class 0 has no weakness and the class 1 has them all. Each leadership star is worth 5.</summary>
    public static readonly CombatData Combat = new(
        [[], Enum.GetValues<Effectiveness>()],
        [
            .. Enum.GetValues<WeaponType>().Select(type => type switch
            {
                WeaponType.Sword => new[] { WeaponType.Lance },
                WeaponType.Lance => [WeaponType.Axe],
                WeaponType.Fire => [WeaponType.Thunder, WeaponType.Light],
                _ => [],
            }),
        ],
        [0, 5, 10, 15, 20, 25],
        [[11, 12]],
        [[21, 22, 23]],
        new CriticalBonuses(Sibling: 15, Lover: 25, TriangleAttack: 60));

    public static Stats All(int value) => new(value, value, value, value, value, value, value, value);

    public static int HolyItemOf(HolyBloodline bloodline) => 100 + (int)bloodline;

    public static CharacterData Character(int id = 1, CharacterKind kind = CharacterKind.Static) => new()
    {
        Id = id,
        Kind = kind,
        JapaneseName = "人",
        ClassId = 0,
        Level = 1,
        Gender = Gender.Male,
        ItemIds = [],
        PersonalStats = kind is CharacterKind.Static or CharacterKind.Holy ? All(1) : null,
    };

    /// <summary>A class that can use nothing but the given weapons.</summary>
    public static ClassData Class(params (WeaponType Type, WeaponRank Rank)[] ranks) => new()
    {
        Id = 0,
        JapaneseName = "職",
        PromotionLevel = 20,
        BaseStats = All(10),
        Growths = All(50),
        WeaponRanks = Enum.GetValues<WeaponType>().ToDictionary(
            type => type,
            type => ranks.Where(rank => rank.Type == type).Select(rank => rank.Rank).FirstOrDefault(WeaponRank.None)),
        Movement = 6,
        MovementType = default,
        TerrainAvoidTable = 0,
        Skills = [],
        RawMoney = 0,
    };

    public static ItemData Weapon(
        int id = 0,
        WeaponType type = WeaponType.Sword,
        WeaponRank rank = WeaponRank.C,
        int statBonusId = 0,
        int? durability = 50,
        WeaponTrait trait = WeaponTrait.None,
        int minRange = 1,
        int maxRange = 1) => new()
        {
            Id = id,
            JapaneseName = "剣",
            EquipmentType = type == WeaponType.Staff ? EquipmentType.Staff : EquipmentType.Weapon,
            Durability = durability,
            Cost = 0,
            StatBonusId = statBonusId,
            StaffEffectId = 0,
            Rank = rank,
            Skills = [],
            Weapon = new WeaponData
            {
                Type = type,
                Might = 0,
                Accuracy = 0,
                Weight = 0,
                MinRange = minRange,
                MaxRange = maxRange,
                EffectiveAgainst = [],
                Trait = trait,
                AdditionalInfo = 0,
            },
        };

    public static ItemData Ring(int statBonusId, int id = 50) => new()
    {
        Id = id,
        JapaneseName = "リング",
        EquipmentType = EquipmentType.Ring,
        Cost = 0,
        StatBonusId = statBonusId,
        StaffEffectId = 0,
        Rank = WeaponRank.None,
        Skills = [],
    };

    /// <summary>A unit with stats of its own, on the first tile.</summary>
    public static BattleUnit Unit(int id = 0, params ItemData[] items) => new()
    {
        Id = id,
        Character = Character(),
        Class = Class((WeaponType.Sword, WeaponRank.A)),
        Level = 1,
        PersonalStats = All(1),
        Hp = 1,
        Army = 0,
        Position = new Tile(0, 0),
        Inventory = items.Select(item => new InventoryItem(item, item.Durability)).ToImmutableArray(),
    };

    private static WeaponType WeaponTypeOf(HolyBloodline bloodline) => bloodline switch
    {
        HolyBloodline.Baldr or HolyBloodline.Od or HolyBloodline.Hodr => WeaponType.Sword,
        HolyBloodline.Dain or HolyBloodline.Njorun => WeaponType.Lance,
        HolyBloodline.Vala => WeaponType.Fire,
        _ => WeaponType.Dark,
    };
}
