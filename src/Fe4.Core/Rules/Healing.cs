using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>Whom a unit can heal with a staff, and how much.</summary>
/// <remarks>Only the staff of the prologue, Heal, has rules. The others that heal are not offered yet.</remarks>
public static class Healing
{
    /// <summary>The <see cref="ItemData.StaffEffectId"/> of Heal.</summary>
    private const int HealEffect = 1;

    private const int Base = 10;
    private const int CostPerExperience = 20;

    /// <summary>Returns the places in the inventory of the staves that a unit can heal with as it is now.</summary>
    public static ImmutableArray<int> StavesOf(BattleUnit unit, HolyBloodData holyBlood) =>
        [.. Enumerable.Range(0, unit.Inventory.Length).Where(slot => CanUse(unit, unit.Inventory[slot].Item, holyBlood))];

    /// <summary>
    /// Returns every way in which a unit can heal another inside the castle where both are. The distance does not matter there.
    /// </summary>
    public static ImmutableArray<HealChoice> ChoicesInside(BattleState state, BattleUnit unit, HolyBloodData holyBlood) =>
        Castles.CanActInside(state, unit)
            ?
            [
                .. from slot in StavesOf(unit, holyBlood)
                   from target in state.UnitsInside
                   where target.InsideCastle == unit.InsideCastle && NeedsItFrom(state, unit, target)
                   select new HealChoice(unit.Position, slot, target.Id, HpAfter(unit, slot, target, holyBlood)),
            ]
            : [];

    /// <summary>Returns the HP that a unit would have after another heals it.</summary>
    /// <param name="slot">The place in the healer's inventory of the staff, counted from 0.</param>
    public static int HpAfter(BattleUnit healer, int slot, BattleUnit target, HolyBloodData holyBlood)
    {
        var amount = UnitStats.Magic(healer, holyBlood).Total + Base;
        // The original spends the use first, and then does not recognize the staff that has just broken. It takes it for a better one.
        if (Wear.IsLastUse(healer, slot))
        {
            amount *= 2;
        }

        return Math.Min(target.Hp + amount, UnitStats.MaxHp(target));
    }

    internal static bool CanUse(BattleUnit unit, ItemData item, HolyBloodData holyBlood) =>
        item is { EquipmentType: EquipmentType.Staff, StaffEffectId: HealEffect } && Equipment.IsUseful(unit, item, holyBlood);

    /// <summary>Whether a unit could heal another if it had it at hand. Nobody heals itself.</summary>
    internal static bool NeedsItFrom(BattleState state, BattleUnit unit, BattleUnit target) =>
        target.Id != unit.Id && IsFriend(state, unit, target) && target.Hp < UnitStats.MaxHp(target);

    internal static bool IsFriend(BattleState state, BattleUnit unit, BattleUnit target) =>
        state.RelationBetween(unit, target) is Allegiance.Own or Allegiance.Allied;

    /// <summary>What using a staff teaches: the more each use costs, the more.</summary>
    internal static int ExperienceFor(ItemData staff) =>
        (staff.Durability is > 0 and var uses ? staff.Cost / uses / CostPerExperience : 0) + Base;
}
