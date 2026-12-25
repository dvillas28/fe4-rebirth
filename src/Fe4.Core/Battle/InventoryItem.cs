using Fe4.Core.Data;

namespace Fe4.Core.Battle;

/// <summary>An item someone carries.</summary>
/// <param name="UsesLeft">Null if it never wears out, as the items of generic enemies.</param>
/// <param name="Kills">How many enemies it has defeated, which makes a weapon deal critical hits.</param>
/// <param name="Unbroken">What <paramref name="Item"/> was before it ran out of uses, to repair it. Null if it is not broken.</param>
/// <param name="Number">Which of the items that exist once in the game it is. Null for what only an enemy carries.</param>
public sealed record InventoryItem(ItemData Item, int? UsesLeft, int Kills = 0, ItemData? Unbroken = null, int? Number = null);
