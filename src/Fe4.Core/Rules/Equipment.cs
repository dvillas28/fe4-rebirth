using System.Collections.Immutable;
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

        return HasRankFor(unit, item, weapon, holyBlood);
    }

    /// <summary>
    /// Returns the places in the inventory of the weapons among which a unit can choose which one to have equipped, with the one it
    /// has first. As in the original, there are none if it can only use one, and a silenced unit cannot equip magic.
    /// </summary>
    public static ImmutableArray<int> ChoicesOf(BattleUnit unit, HolyBloodData holyBlood)
    {
        ImmutableArray<int> slots =
        [
            .. Enumerable.Range(0, unit.Inventory.Length)
                .Where(slot => unit.Inventory[slot].Item is var item
                    && CanEquip(unit, item, holyBlood)
                    && IsUseful(unit, item, holyBlood))
                .OrderByDescending(slot => slot == unit.EquippedSlot),
        ];
        return slots.Length > 1 ? slots : [];
    }

    /// <summary>
    /// Whether an item is of any use to a unit as it is now. A silenced one cannot use magic or staves. Rings always work, just by
    /// being carried.
    /// </summary>
    public static bool IsUseful(BattleUnit unit, ItemData item, HolyBloodData holyBlood)
    {
        if (item.EquipmentType is not (EquipmentType.Weapon or EquipmentType.Staff) || item.Weapon is not { } weapon)
        {
            return true;
        }

        if (unit.Status == UnitStatus.Silence && (weapon.Type == WeaponType.Staff || IsMagic(weapon.Type)))
        {
            return false;
        }

        return item.EquipmentType == EquipmentType.Staff
            ? item.Durability != 0 && HasRankFor(unit, item, weapon, holyBlood)
            : CanEquip(unit, item, holyBlood);
    }

    /// <summary>
    /// Whether a unit could use an item, which is what the shops ask. It is less than <see cref="CanEquip"/>: anyone can take a
    /// holy weapon or a drained tome.
    /// </summary>
    public static bool CanUse(BattleUnit unit, ItemData item, HolyBloodData holyBlood)
    {
        if (item.EquipmentType is not (EquipmentType.Weapon or EquipmentType.Staff) || item.Weapon is not { } weapon)
        {
            return true;
        }

        if (item.EquipmentType == EquipmentType.Weapon
            && weapon.Trait == WeaponTrait.FemaleOnly
            && unit.Character.Gender != Gender.Female)
        {
            return false;
        }

        var rank = WeaponRanks.Of(unit.Class, unit.Character.HolyBlood, weapon.Type, holyBlood);
        return item.Rank == WeaponRank.Holy || rank == WeaponRank.Holy || (rank != WeaponRank.None && rank <= item.Rank);
    }

    /// <summary>Returns a unit after it gets a new item, which it equips if it had no weapon.</summary>
    /// <param name="number">See <see cref="InventoryItem.Number"/>.</param>
    internal static BattleUnit Receive(BattleUnit unit, ItemData item, int number, HolyBloodData holyBlood) =>
        Receive(unit, new InventoryItem(item, item.Durability, Number: number), holyBlood);

    /// <summary>Returns a unit after it gets an item, which it equips if it had no weapon.</summary>
    internal static BattleUnit Receive(BattleUnit unit, InventoryItem item, HolyBloodData holyBlood)
    {
        var after = unit with { Inventory = unit.Inventory.Add(item) };
        return after.EquippedSlot is null ? after with { EquippedSlot = FirstUsableWeapon(after, holyBlood) } : after;
    }

    /// <summary>Returns a unit without an item. If it was equipped, the first weapon that it can use takes its place.</summary>
    internal static BattleUnit Remove(BattleUnit unit, int slot, HolyBloodData holyBlood)
    {
        var after = unit with { Inventory = unit.Inventory.RemoveAt(slot) };
        return after with
        {
            EquippedSlot = unit.EquippedSlot == slot ? FirstUsableWeapon(after, holyBlood)
                : unit.EquippedSlot > slot ? unit.EquippedSlot - 1
                : unit.EquippedSlot,
        };
    }

    /// <summary>Whether its rank is enough, and for a holy weapon, its blood.</summary>
    private static bool HasRankFor(BattleUnit unit, ItemData item, WeaponData weapon, HolyBloodData holyBlood)
    {
        var rank = WeaponRanks.Of(unit.Class, unit.Character.HolyBlood, weapon.Type, holyBlood);
        if (rank == WeaponRank.None)
        {
            return false;
        }

        if (item.Rank == WeaponRank.Holy)
        {
            return item.Durability == 0 || unit.Character.HolyBlood.Any(
                blood => blood.IsMajor && holyBlood.Of(blood.Bloodline).HolyItemId == item.Id);
        }

        return rank == WeaponRank.Holy || rank <= item.Rank;
    }

    private static bool IsMagic(WeaponType type) => type is
        WeaponType.Fire or WeaponType.Thunder or WeaponType.Wind or WeaponType.Light or WeaponType.Dark;
}
