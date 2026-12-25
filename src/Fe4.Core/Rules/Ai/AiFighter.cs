using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules.Ai;

/// <summary>What the AI takes into account of a unit to guess how a fight would go. It is not updated with what happens.</summary>
/// <param name="Weapon">Null if it has none.</param>
/// <param name="Type">Its weapon's. Without one, the original counts it as a sword.</param>
internal sealed record AiFighter(BattleUnit Unit, ItemData? Weapon, WeaponType Type, int Might, int Defense, int Resistance)
{
    /// <summary>Looks at a unit with the weapon in a place of its inventory, or with none.</summary>
    public static AiFighter Of(BattleUnit unit, int? slot, HolyBloodData holyBlood)
    {
        var item = slot is { } place ? unit.Inventory[place].Item : null;
        return new AiFighter(
            unit,
            item,
            item?.Weapon?.Type ?? WeaponType.Sword,
            item?.Weapon is { } weapon ? weapon.Might + Strength(unit, item, weapon, holyBlood) : 0,
            UnitStats.Defense(unit, holyBlood).Total,
            UnitStats.Resistance(unit, holyBlood).Total);
    }

    /// <summary>What it has against a weapon.</summary>
    public int DefenseAgainst(WeaponType type) => IsMagic(type) ? Resistance : Defense;

    private static int Strength(BattleUnit unit, ItemData item, WeaponData weapon, HolyBloodData holyBlood)
    {
        var holding = Holding(unit, item);
        return IsMagic(weapon.Type) ? UnitStats.Magic(holding, holyBlood).Total : UnitStats.Strength(holding, holyBlood).Total;
    }

    /// <summary>Returns the unit as if it had an item equipped, which can change its stats.</summary>
    public static BattleUnit Holding(BattleUnit unit, ItemData item)
    {
        for (var slot = 0; slot < unit.Inventory.Length; slot++)
        {
            if (unit.Inventory[slot].Item.Id == item.Id)
            {
                return unit with { EquippedSlot = slot };
            }
        }

        return unit;
    }

    public static bool IsMagic(WeaponType type) => type >= WeaponType.Staff;
}

/// <summary>How the AI guesses the damage of a hit. It leaves out leaders, lovers and skills.</summary>
internal sealed class DamageGuess(CombatData combat, TerrainData terrain, HolyBloodData holyBlood)
{
    private const int TriangleBonus = 20;
    private const int CertainChance = 100;

    /// <summary>
    /// Returns the damage that an attack would do, by how likely it is to hit, and what it would do if it did. Null if it
    /// does not reach or does nothing. An attacker without a weapon does 0.
    /// </summary>
    /// <param name="defenderTerrain">The number of the terrain that helps the defender.</param>
    public (int Expected, int OnHit)? Between(AiFighter attacker, AiFighter defender, int defenderTerrain, int distance)
    {
        if (attacker.Weapon?.Weapon is not { } weapon)
        {
            return (0, 0);
        }

        return distance < weapon.MinRange || distance > weapon.MaxRange
            ? null
            : Hit(attacker, defender, defenderTerrain, weapon.EffectiveAgainst.Contains);
    }

    /// <summary>
    /// Returns whether an attack would do anything to someone the unit can get to. The original has two oversights here:
    /// the defender always stands on the first terrain, and what decides if the weapon does double damage is not the
    /// weapon but the attacker's movement.
    /// </summary>
    /// <param name="movement">In tenths, plus the one that the original adds.</param>
    public bool DoesAnything(AiFighter attacker, AiFighter defender, int movement) =>
        Hit(attacker, defender, defenderTerrain: 0, weakness => (movement >> (int)weakness & 1) != 0) is not null;

    /// <summary>Returns whether a hit between a castle and its gate would do anything. It leaves out the weapon triangle.</summary>
    public bool DoesAnythingAcrossGate(AiFighter attacker, AiFighter defender, int castleTerrain) =>
        attacker.Weapon is not null
        && attacker.Might > defender.DefenseAgainst(attacker.Type)
        && HitOf(attacker) > AvoidOf(defender, castleTerrain);

    private (int Expected, int OnHit)? Hit(
        AiFighter attacker, AiFighter defender, int defenderTerrain, Func<Effectiveness, bool> isEffectiveAgainst)
    {
        var isEffective = combat.ClassWeaknesses[defender.Unit.Class.Id].Any(isEffectiveAgainst);
        var damage = attacker.Might * (isEffective ? 2 : 1) - defender.DefenseAgainst(attacker.Type);
        var chance = HitOf(attacker) + Advantage(attacker, defender)
            - AvoidOf(defender, defenderTerrain) - Advantage(defender, attacker);
        // The original turns the chance into a part of 256.
        return damage > 0 && chance > 0
            ? (damage * (Math.Min(chance, CertainChance) * 256 / 100) / 256, damage)
            : null;
    }

    private int Advantage(AiFighter one, AiFighter over) => combat.HasAdvantage(one.Type, over.Type) ? TriangleBonus : 0;

    private int HitOf(AiFighter fighter)
    {
        var item = fighter.Weapon!;
        return Math.Max(0, item.Weapon!.Accuracy + 2 * UnitStats.Skill(AiFighter.Holding(fighter.Unit, item), holyBlood).Total);
    }

    private int AvoidOf(AiFighter fighter, int terrainId)
    {
        var unit = fighter.Unit;
        var speed = UnitStats.Speed(unit, holyBlood).Total - (fighter.Weapon?.Weapon?.Weight ?? 0);
        return 2 * speed + (UnitStats.Luck(unit) ?? 0) + terrain.AvoidOf(terrainId, unit.Class.TerrainAvoidTable);
    }
}
