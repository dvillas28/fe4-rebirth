namespace Fe4.Extractor;

/// <summary>The items that exist once in the whole game, which the original numbers apart.</summary>
internal sealed class PlayerItems(Rom rom)
{
    private const int Table = 0x83F489;
    private const int Count = 140;

    /// <summary>Returns the item behind one of those numbers, which go from 1.</summary>
    public int ItemOf(int playerItem) => playerItem is >= 1 and <= Count
        ? rom.Byte(Table + playerItem - 1)
        : throw new RomException($"Unknown player item {playerItem}.");
}
