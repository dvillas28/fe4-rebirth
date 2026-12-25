namespace Fe4.Core.Data;

/// <summary>What a castle's town offers. The original keeps a bit for each.</summary>
public enum TownService
{
    Arena = 0x04,
    Augury = 0x08,
    Depot = 0x10,
    RepairShop = 0x20,

    /// <summary>It buys from the units, and sells what they sold.</summary>
    SecondhandShop = 0x40,
    ItemShop = 0x80,
}
