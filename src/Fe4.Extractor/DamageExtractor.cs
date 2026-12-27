using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>
/// Reads how the map changes when a village is visited or raided, and when a village or a castle is destroyed.
/// </summary>
public sealed class DamageExtractor(Rom rom)
{
    private const int Bank = 0x870000;

    // For each kind of location: its gold, some distances from its tile, and the tiles it has once it is destroyed.
    private const int Types = 0x87F453;
    private const int CastleType = 0;
    private const int VillageType = 2;

    private const int ClosedVillage = 0xF096;

    // The number of the village chooses one of four orders to destroy its buildings. Each goes from the worst damage to the least.
    private const int Patterns = 0x87F0A4;
    private const int PatternCount = 4;
    private const int RaidsBeforeTheLast = 9;

    private const int KeepsTile = 0xFFFF;
    private const int MaxSide = 4;

    public TileChange[] OfCastle(int x, int y) => [Destroyed(CastleType, x, y)];

    public TileChange OfClosedVillage(int x, int y) => ReadChange(VillageType, ClosedVillage, x, y);

    /// <param name="id">The village's number.</param>
    public TileChange[] OfVillage(int id, int x, int y)
    {
        var pattern = Patterns + rom.Word(Patterns + id % PatternCount * 2);
        var raids = Enumerable.Range(1, RaidsBeforeTheLast)
            .Select(raid => ReadChange(VillageType, rom.Word(pattern + (RaidsBeforeTheLast - raid) * 2), x, y));
        return [.. raids, Destroyed(VillageType, x, y)];
    }

    /// <summary>Returns where a kind of location is described. The first word is its gold.</summary>
    internal static int TypeAddress(Rom rom, int type) => Types + rom.Word(Types + type * 2);

    private TileChange Destroyed(int type, int x, int y) => ReadChange(type, rom.Word(TypeAddress(rom, type) + 8), x, y);

    /// <param name="x">Of the location.</param>
    /// <param name="y">Of the location.</param>
    private TileChange ReadChange(int type, int pointer, int x, int y)
    {
        var address = Bank | pointer;
        var (width, height) = (rom.Byte(address), rom.Byte(address + 1));
        if (width is 0 or > MaxSide || height is 0 or > MaxSide)
        {
            throw new RomException($"The change of the map at ${address:X6} has an unknown size, {width}x{height}.");
        }

        var tiles = Enumerable.Range(0, height)
            .Select(row => Enumerable.Range(0, width)
                .Select(column => rom.Word(address + 2 + (row * width + column) * 2))
                .Select(tile => tile == KeepsTile ? (int?)null : tile)
                .ToArray())
            .ToArray();
        var description = TypeAddress(rom, type);
        return new TileChange(x + (sbyte)rom.Byte(description + 2), y + (sbyte)rom.Byte(description + 3), tiles);
    }
}
