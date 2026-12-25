using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Saves;

/// <summary>An <see cref="InventoryItem"/> of a saved game. The items themselves are saved by their IDs.</summary>
public sealed record SavedItem
{
    public required int Item { get; init; }

    public int? UsesLeft { get; init; }

    public required int Kills { get; init; }

    public int? Unbroken { get; init; }

    public int? Number { get; init; }

    internal static SavedItem Of(InventoryItem item) => new()
    {
        Item = item.Item.Id,
        UsesLeft = item.UsesLeft,
        Kills = item.Kills,
        Unbroken = item.Unbroken?.Id,
        Number = item.Number,
    };

    internal InventoryItem Restore(IReadOnlyDictionary<int, ItemData> items) => new(
        SavedRows.Find(items, Item, "item"),
        UsesLeft,
        Kills,
        Unbroken is { } unbroken ? SavedRows.Find(items, unbroken, "item") : null,
        Number);
}
