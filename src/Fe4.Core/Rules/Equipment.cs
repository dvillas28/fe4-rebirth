using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>Decides which weapons a unit can equip.</summary>
public static class Equipment
{
    /// <summary>Returns the place in the inventory of the weapon a unit starts with, or null if it can use none.</summary>
    public static int? FirstUsableWeapon(BattleUnit unit, HolyBloodData holyBlood)
    {
        for (var slot = 0; slot < unit.Inventory.Length; slot++)
        {
            if (CanEquip(unit, unit.Inventory[slot].Item, holyBlood))
            {
                return slot;
            }
        }

        return null;
    }

    /// <summary>Staves and rings are never equipped.</summary>
    public static bool CanEquip(BattleUnit unit, ItemData item, HolyBloodData holyBlood)
    {
        if (item.EquipmentType != EquipmentType.Weapon || item.Weapon is not { } weapon)
        {
            return false;
        }

        if (weapon.Trait == WeaponTrait.FemaleOnly && unit.Character.Gender != Gender.Female)
        {
            return false;
        }

        // A broken weapon still hits, but a drained tome does nothing.
        var isBroken = item.Durability == 0;
        if (isBroken && IsMagic(weapon.Type))
        {
            return false;
        }

        var rank = WeaponRanks.Of(unit.Class, unit.Character.HolyBlood, weapon.Type, holyBlood);
        if (rank == WeaponRank.None)
        {
            return false;
        }

        if (item.Rank == WeaponRank.Holy)
        {
            return isBroken || unit.Character.HolyBlood.Any(
                blood => blood.IsMajor && holyBlood.Of(blood.Bloodline).HolyItemId == item.Id);
        }

        return rank == WeaponRank.Holy || rank <= item.Rank;
    }

    /// <summary>Returns a unit after it gets an item, which it equips if it had no weapon.</summary>
    internal static BattleUnit Receive(BattleUnit unit, ItemData item, HolyBloodData holyBlood)
    {
        var after = unit with { Inventory = unit.Inventory.Add(new InventoryItem(item, item.Durability)) };
        return after.EquippedSlot is null ? after with { EquippedSlot = FirstUsableWeapon(after, holyBlood) } : after;
    }

    private static bool IsMagic(WeaponType type) => type is
        WeaponType.Fire or WeaponType.Thunder or WeaponType.Wind or WeaponType.Light or WeaponType.Dark;
}
