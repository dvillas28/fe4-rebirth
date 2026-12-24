using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>A stat as the original shows it: what the unit has and, apart, what its equipment adds.</summary>
public readonly record struct StatValue(int Base, int Bonus)
{
    public int Total => Base + Bonus;
}

/// <summary>Works out a unit's stats from its character, its class and its equipment.</summary>
public static class UnitStats
{
    private const int HighestHp = 80;
    private const int HighestBase = 30;
    private const int RingBonus = 5;
    private const int LegRingBonus = 3;
    private const int SwordBonus = 7;

    // Weapons and rings each number their bonuses separately. The first ones of the weapons are the
    // holy ones, in the order of the bloodlines.
    private const int ShieldSword = 14;
    private const int BarrierSword = 15;

    private enum Ring
    {
        Speed = 1,
        Magic = 2,
        Power = 3,
        Shield = 4,
        Barrier = 5,
        Leg = 6,
        Skill = 7,
    }

    /// <summary>Characters with stats of their own have all their HP in them. For the rest, it grows with the level.</summary>
    public static int MaxHp(CharacterData character, ClassData unitClass) =>
        MaxHp(character.PersonalStats, unitClass, character.Level);

    public static int MaxHp(BattleUnit unit) => MaxHp(unit.PersonalStats, unit.Class, unit.Level);

    public static StatValue Strength(BattleUnit unit, HolyBloodData holyBlood) =>
        Combat(unit, holyBlood, stats => stats.Strength, Ring.Power);

    public static StatValue Magic(BattleUnit unit, HolyBloodData holyBlood) =>
        Combat(unit, holyBlood, stats => stats.Magic, Ring.Magic);

    public static StatValue Skill(BattleUnit unit, HolyBloodData holyBlood) =>
        Combat(unit, holyBlood, stats => stats.Skill, Ring.Skill);

    public static StatValue Speed(BattleUnit unit, HolyBloodData holyBlood) =>
        Combat(unit, holyBlood, stats => stats.Speed, Ring.Speed);

    public static StatValue Defense(BattleUnit unit, HolyBloodData holyBlood) =>
        Combat(unit, holyBlood, stats => stats.Defense, Ring.Shield, ShieldSword);

    public static StatValue Resistance(BattleUnit unit, HolyBloodData holyBlood) =>
        Combat(unit, holyBlood, stats => stats.Resistance, Ring.Barrier, BarrierSword);

    /// <summary>Null for generic enemies, which have none. The original shows it as 0 and leaves it out of its sums.</summary>
    public static int? Luck(BattleUnit unit) => unit.PersonalStats?.Luck;

    /// <summary>In whole points, not in the tenths that terrains cost.</summary>
    public static StatValue Movement(BattleUnit unit) =>
        new(unit.Class.Movement, Carries(unit, Ring.Leg) ? LegRingBonus : 0);

    private static int MaxHp(Stats? personal, ClassData unitClass, int level) => personal is { } own
        ? Math.Min(own.Hp, HighestHp)
        // The original has no limit here.
        : Grown(unitClass, level, stats => stats.Hp);

    private static StatValue Combat(
        BattleUnit unit, HolyBloodData holyBlood, Func<Stats, int> stat, Ring ring, int? specialSword = null)
    {
        var own = unit.PersonalStats is { } personal
            ? Math.Min(stat(unit.Class.BaseStats) + stat(personal), HighestBase)
            // The original has no limit here either.
            : Grown(unit.Class, unit.Level, stat);

        // Two equal rings count as one.
        var bonus = Carries(unit, ring) ? RingBonus : 0;
        if (unit.EquippedWeapon is { StatBonusId: > 0 } weapon)
        {
            if (weapon.StatBonusId <= HolyBloodData.BloodlineCount)
            {
                bonus += stat(holyBlood.Of((HolyBloodline)(weapon.StatBonusId - 1)).WeaponBonus);
            }
            else if (weapon.StatBonusId == specialSword)
            {
                bonus += SwordBonus;
            }
        }

        return new StatValue(own, bonus);
    }

    private static int Grown(ClassData unitClass, int level, Func<Stats, int> stat) =>
        stat(unitClass.BaseStats) + stat(unitClass.Growths) * level / 100;

    private static bool Carries(BattleUnit unit, Ring ring) => unit.Inventory.Any(
        carried => carried.Item.EquipmentType == EquipmentType.Ring && carried.Item.StatBonusId == (int)ring);
}
