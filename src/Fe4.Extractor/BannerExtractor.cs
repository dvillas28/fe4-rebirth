using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads which tile shows who has each castle.</summary>
public sealed class BannerExtractor(Rom rom)
{
    private const int CastleType = 0;

    // A tile of the wall tells the look of the castle: the first one, the fourth or the seventh from here.
    private const int FirstLook = 0x50;
    private const int TilesPerLook = 3;
    private const int LookCount = 3;

    // Where the banners of each look are, counted from the start of the table.
    private const int Looks = 0x87F007;

    /// <param name="map">The chapter's, as it starts.</param>
    /// <param name="x">Of the castle.</param>
    /// <param name="y">Of the castle.</param>
    public CastleBanner Extract(MapData map, int x, int y)
    {
        var description = DamageExtractor.TypeAddress(rom, CastleType);
        var (left, top) = (x + (sbyte)rom.Byte(description + 4), y + (sbyte)rom.Byte(description + 5));
        if (left < 2 || left >= map.Width || top < 1 || top >= map.Height)
        {
            throw new RomException($"The banner of the castle at ({x}, {y}) is off the map.");
        }

        var wall = map.Tiles[top - 1][left - 2];
        var look = Math.DivRem(wall - FirstLook, TilesPerLook, out var rest);
        if (wall < FirstLook || rest != 0 || look >= LookCount)
        {
            throw new RomException($"The castle at ({x}, {y}) has an unknown look: tile {wall} at ({left - 2}, {top - 1}).");
        }

        // The sides are in the order of Allegiance.
        var tiles = Looks + rom.Word(Looks + look * TilesPerLook);
        var banner = new CastleBanner(
            left, top, rom.Word(tiles), rom.Word(tiles + 2), rom.Word(tiles + 4), rom.Word(tiles + 6));
        foreach (var tile in Enum.GetValues<Allegiance>().Select(banner.Of))
        {
            // The game only draws it, so it cannot change how units move.
            if (tile >= MapData.TileCount || map.Terrains[tile] != map.Terrains[banner.Own])
            {
                throw new RomException($"The banner {tile} of the castle at ({x}, {y}) is not a tile with the same terrain as the others.");
            }
        }

        return map.Tiles[top][left] == banner.Own
            ? banner
            : throw new RomException($"The castle at ({x}, {y}) does not start with the player's banner, tile {banner.Own}.");
    }
}
