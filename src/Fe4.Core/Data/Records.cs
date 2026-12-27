namespace Fe4.Core.Data;

/// <summary>Base stats or growth rates. Classes have no luck, so theirs is always 0.</summary>
public sealed record Stats(
    int Hp,
    int Strength,
    int Magic,
    int Skill,
    int Speed,
    int Defense,
    int Resistance,
    int Luck);

public sealed record HolyBlood(HolyBloodline Bloodline, bool IsMajor);

public sealed record CharacterData
{
    /// <summary>The original's character ID, counted from 1 (Sigurd).</summary>
    public required int Id { get; init; }

    public required CharacterKind Kind { get; init; }

    public required string JapaneseName { get; init; }

    /// <summary>Only known with the English ROM.</summary>
    public string? EnglishName { get; init; }

    public required int ClassId { get; init; }

    public required int Level { get; init; }

    public required Gender Gender { get; init; }

    /// <summary>Item IDs the character starts with.</summary>
    public required IReadOnlyList<int> ItemIds { get; init; }

    /// <summary>
    /// The numbers of those items among the ones that exist once in the game, in the same order. Null for generic enemies,
    /// whose items are not among them.
    /// </summary>
    public IReadOnlyList<int>? ItemNumbers { get; init; }

    /// <summary>Added to the class's base stats. Null when the character has none of its own.</summary>
    public Stats? PersonalStats { get; init; }

    /// <summary>Added to the class's growth rates. Null when the character has none of its own.</summary>
    public Stats? PersonalGrowths { get; init; }

    public IReadOnlyList<Skill> Skills { get; init; } = [];

    public IReadOnlyList<HolyBlood> HolyBlood { get; init; } = [];

    public int? GenerationId { get; init; }

    public int? FatherId { get; init; }

    /// <summary>Whom it loves as soon as both are in the player's army, by its ID. Null for almost everyone.</summary>
    public int? DestinedLoverId { get; init; }

    public int? LeadershipStars { get; init; }

    /// <summary>As stored in the ROM, not yet converted to gold.</summary>
    public int? RawMoney { get; init; }

    /// <summary>An item that exists once in the game and goes to who defeats this character, if any.</summary>
    public int? DropItemId { get; init; }

    /// <summary>
    /// The number of that item among the ones that exist once. Characters of different chapters can share one, and it
    /// goes to who defeats the first.
    /// </summary>
    public int? DropId { get; init; }
}

public sealed record ClassData
{
    /// <summary>The original's class ID, counted from 0 (Cavalier).</summary>
    public required int Id { get; init; }

    public required string JapaneseName { get; init; }

    /// <summary>Only known with the English ROM.</summary>
    public string? EnglishName { get; init; }

    public required int PromotionLevel { get; init; }

    public required Stats BaseStats { get; init; }

    public required Stats Growths { get; init; }

    public required IReadOnlyDictionary<WeaponType, WeaponRank> WeaponRanks { get; init; }

    public required int Movement { get; init; }

    public required MovementType MovementType { get; init; }

    /// <summary>Which of the terrain avoid tables the class uses.</summary>
    public required int TerrainAvoidTable { get; init; }

    public required IReadOnlyList<Skill> Skills { get; init; }

    /// <summary>As stored in the ROM, not yet converted to gold.</summary>
    public required int RawMoney { get; init; }
}

public sealed record ItemData
{
    /// <summary>The original's item ID, counted from 0 (Iron Sword).</summary>
    public required int Id { get; init; }

    public required string JapaneseName { get; init; }

    /// <summary>Only known with the English ROM.</summary>
    public string? EnglishName { get; init; }

    /// <summary>What the original says that it does. Null if it says nothing.</summary>
    public string? JapaneseDescription { get; init; }

    /// <summary>The same in English. Only known with the English ROM.</summary>
    public string? EnglishDescription { get; init; }

    public required EquipmentType EquipmentType { get; init; }

    /// <summary>Null when the item never breaks.</summary>
    public int? Durability { get; init; }

    /// <summary>The item it becomes when it runs out of uses. Null for rings.</summary>
    public int? BrokenItemId { get; init; }

    public required int Cost { get; init; }

    /// <summary>0 for none. Weapons and rings each number their bonuses separately.</summary>
    public required int StatBonusId { get; init; }

    /// <summary>0 for none.</summary>
    public required int StaffEffectId { get; init; }

    public required WeaponRank Rank { get; init; }

    public required IReadOnlyList<Skill> Skills { get; init; }

    /// <summary>Null for rings.</summary>
    public WeaponData? Weapon { get; init; }
}

public sealed record WeaponData
{
    public required WeaponType Type { get; init; }

    public required int Might { get; init; }

    public required int Accuracy { get; init; }

    public required int Weight { get; init; }

    public required int MinRange { get; init; }

    public required int MaxRange { get; init; }

    public required IReadOnlyList<Effectiveness> EffectiveAgainst { get; init; }

    public required WeaponTrait Trait { get; init; }

    /// <summary>A last byte of the record whose meaning depends on the item.</summary>
    public required int AdditionalInfo { get; init; }
}
