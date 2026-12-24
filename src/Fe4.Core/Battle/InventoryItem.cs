using Fe4.Core.Data;

namespace Fe4.Core.Battle;

/// <summary>An item someone carries.</summary>
/// <param name="UsesLeft">Null if it never wears out, as the items of generic enemies.</param>
/// <param name="Kills">How many enemies it has defeated, which makes a weapon deal critical hits.</param>
public sealed record InventoryItem(ItemData Item, int? UsesLeft, int Kills = 0);
