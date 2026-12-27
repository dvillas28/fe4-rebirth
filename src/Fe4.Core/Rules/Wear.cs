using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Rules;

/// <summary>Spends the uses of what the units carry.</summary>
internal static class Wear
{
    /// <summary>Whether what a unit carries wears out. Only the player's does.</summary>
    public static bool Affects(BattleUnit unit) => unit.Army == ChapterData.PlayerArmy && HasRecord(unit);

    /// <summary>The original only keeps the uses, kills and stolen gold of the characters who can be the player's.</summary>
    public static bool HasRecord(BattleUnit unit) => unit.Character.Kind is CharacterKind.Static or CharacterKind.Child;

    /// <summary>Whether using an item once more breaks it.</summary>
    public static bool IsLastUse(BattleUnit unit, int slot) => Affects(unit) && unit.Inventory[slot].UsesLeft == 1;

    /// <summary>Returns a unit after it uses an item once. If it breaks, it turns into another.</summary>
    public static BattleUnit Use(BattleUnit unit, int slot, IReadOnlyDictionary<int, ItemData> items)
    {
        var carried = unit.Inventory[slot];
        if (!Affects(unit) || carried.UsesLeft is not > 0)
        {
            return unit;
        }

        var left = carried with { UsesLeft = carried.UsesLeft - 1 };
        if (left.UsesLeft == 0)
        {
            if (carried.Item.BrokenItemId is not { } brokenId || !items.TryGetValue(brokenId, out var broken))
            {
                throw new InvalidOperationException(
                    $"There is no item for what item {carried.Item.Id} becomes when it breaks. Run the extractor again, as the README says.");
            }

            left = left with { Item = broken, Unbroken = carried.Item };
        }

        return unit with { Inventory = unit.Inventory.SetItem(slot, left) };
    }
}
