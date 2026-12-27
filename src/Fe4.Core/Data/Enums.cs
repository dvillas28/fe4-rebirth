namespace Fe4.Core.Data;

public enum Gender
{
    Male = 0x00,
    Female = 0x01,
    None = 0xFF,
}

/// <summary>How the original stores a character, which decides the fields it has.</summary>
public enum CharacterKind
{
    /// <summary>Playable, with stats of its own.</summary>
    Static = 0,

    /// <summary>A child of the second generation, whose stats come from the parents.</summary>
    Child = 1,

    /// <summary>A boss or ally with stats of its own.</summary>
    Holy = 2,

    /// <summary>A generic enemy, whose stats come from its class and level.</summary>
    Enemy = 3,
}

public enum Skill
{
    Canto,
    Pavise,
    Wrath,
    Pursuit,
    Adept,
    Steal,
    Dance,
    Dismount,
    Charm,
    /// <summary>Taken prisoner instead of dying.</summary>
    PrisonerOfWar,
    Nihil,
    Miracle,
    Critical,
    Vantage,
    Accost,
    Astra,
    Luna,
    Sol,
    Holy,
    Darkness,
    Renewal,
    Paragon,
    Escape,
    Recover,
    Bargain,
    Return,

    /// <summary>A bit the Troubadour class has set and nothing in the original reads.</summary>
    Unused,
}

public enum HolyBloodline
{
    Baldr,
    Naga,
    Dain,
    Njorun,
    Od,
    Ullr,
    Nal,
    Vala,
    Thrud,
    Forseti,
    Bragi,
    Hodr,
    Loptous,
}

public enum WeaponRank
{
    A = 0,
    B = 1,
    C = 2,
    None = 3,
    Holy = 0xFF,
}

public enum WeaponType
{
    Sword = 0,
    Lance = 1,
    Axe = 2,
    Bow = 3,
    Staff = 4,
    Fire = 5,
    Thunder = 6,
    Wind = 7,
    Light = 8,
    Dark = 9,
}

public enum EquipmentType
{
    Weapon = 0,
    Staff = 1,
    Ring = 2,
}

public enum WeaponTrait
{
    None = 0x00,
    RangedMagicSword = 0x01,
    PermanentMagicSword = 0x02,
    LifeSteal = 0x03,
    Brave = 0x04,
    Uncounterable = 0x05,
    StatusSword = 0x06,
    HalveAttack = 0x07,
    NegateHalveAttack = 0x08,
    Hel = 0x09,
    FemaleOnly = 0x0A,
}

public enum Effectiveness
{
    Cavalry,
    Fliers,
    Dragons,
    Armor,
    Mages,
}

public enum MovementType
{
    Tier1Mounted = 0,
    Tier2Mounted = 1,
    Flying = 2,
    Infantry = 3,
    Armor = 4,
    Soldier = 5,
    HeavyInfantry = 6,
    Brigand = 7,
    Pirate = 8,
    LightInfantry = 9,
    Mage = 10,
    Thief = 11,
    Civilian = 12,
    Ballistician = 13,
    DarkPrince = 14,
}
