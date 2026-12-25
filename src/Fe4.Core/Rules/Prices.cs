using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>What items cost in a town. They depend on the uses that each one has left.</summary>
public static class Prices
{
    private const int OfBrokenItem = 1000;

    /// <summary>Returns what a unit pays for an item. <see cref="Skill.Bargain"/> halves it.</summary>
    public static int ToBuy(BattleUnit unit, InventoryItem carried)
    {
        var item = Whole(carried);
        return ForUnit(unit, carried.UsesLeft switch
        {
            null => item.Cost,
            0 => OfBrokenItem,
            var left when left == item.Durability => item.Cost,
            // The original rounds before it doubles.
            _ => 2 * ToSell(carried),
        });
    }

    /// <summary>Returns what the shop gives for an item. It is nothing if it is broken.</summary>
    public static int ToSell(InventoryItem carried)
    {
        var item = Whole(carried);
        return carried.UsesLeft is { } left && item.Durability is { } most ? item.Cost / 2 * left / most : item.Cost / 2;
    }

    /// <summary>
    /// Returns what a unit pays to get back all the uses that an item lost, or 0 if it lost none. <see cref="Skill.Bargain"/>
    /// halves it.
    /// </summary>
    public static int ToRepair(BattleUnit unit, InventoryItem carried)
    {
        var item = Whole(carried);
        return carried.UsesLeft is { } left && item.Durability is { } most
            ? ForUnit(unit, item.Cost * (most - left) / most)
            : 0;
    }

    /// <summary>Returns what a unit pays for each use when it cannot pay for all of them.</summary>
    internal static int ToRepairOneUse(BattleUnit unit, InventoryItem carried)
    {
        var item = Whole(carried);
        return ForUnit(unit, item.Cost / item.Durability!.Value);
    }

    /// <summary>Returns what an item is when it is not broken.</summary>
    internal static ItemData Whole(InventoryItem carried) => carried.Unbroken ?? carried.Item;

    private static int ForUnit(BattleUnit unit, int price) => UnitSkills.Has(unit, Skill.Bargain) ? price / 2 : price;
}
