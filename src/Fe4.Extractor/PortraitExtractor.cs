namespace Fe4.Extractor;

/// <summary>Assembles the face at the left of the sheet and its two mouth patches at the bottom right.</summary>
public sealed class PortraitExtractor(Rom rom)
{
    private const int Portraits = 0x8B9A88;
    private const int Graphics = 0x8AB4F9;
    private const int Palettes = 0x8AB7E1;

    // Part of the instruction that replaces one color of the palette, and which one it is.
    private const int ColorOnWorldMap = 0x8B8372;
    private const int ReplacedOnWorldMap = 14;

    public Image Extract(int id) => Extract(id, onWorldMap: false);

    /// <summary>The same portrait as the narration shows it, with one color changed.</summary>
    public Image ExtractForWorldMap(int id) => Extract(id, onWorldMap: true);

    private Image Extract(int id, bool onWorldMap)
    {
        if (id is < 1 or > 696)
        {
            throw new RomException($"Unknown portrait {id}. Check the dialogue portrait command.");
        }

        var index = rom.Word(Portraits + (id - 1) * 2);
        if (index >= 248)
        {
            throw new RomException($"Unknown portrait data {index} for {id}. Check the portrait table.");
        }

        var colors = rom.Bytes(rom.Pointer(Palettes + index * 3), TileGraphics.BytesPerPalette).ToArray();
        if (onWorldMap)
        {
            rom.Bytes(ColorOnWorldMap, 2).CopyTo(colors.AsSpan(ReplacedOnWorldMap * 2));
        }

        var palette = TileGraphics.ReadPalette(colors);
        var tiles = TileGraphics.ReadTiles(Decompressor.Decompress(rom, rom.Pointer(Graphics + index * 3), 64 * TileGraphics.BytesPerTile));
        var image = new Image(80, 64);
        for (var t = 0; t < tiles.Length; t++)
        {
            var column = t % 16;
            var left = (column < 6 ? column : column - 6) * 8;
            var top = t / 16 * 8 + (column < 6 ? 0 : 32);
            for (var pixel = 0; pixel < 64; pixel++)
            {
                image[left + pixel % 8, top + pixel / 8] = palette[tiles[t][pixel]];
            }
        }

        return image;
    }
}
