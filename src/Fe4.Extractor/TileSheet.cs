using System.Buffers.Binary;

namespace Fe4.Extractor;

/// <summary>The graphics and palettes of a screen, by the numbers that its tile maps use.</summary>
public sealed class TileSheet
{
    public const int BytesPerEntry = 2;

    private readonly Dictionary<int, byte[]> _tiles = [];
    private readonly Dictionary<int, Rgba[]> _palettes = [];

    /// <param name="first">The number of the first one.</param>
    public TileSheet Add(int first, ReadOnlySpan<byte> graphics)
    {
        foreach (var tile in TileGraphics.ReadTiles(graphics))
        {
            _tiles[first++] = tile;
        }

        return this;
    }

    /// <summary>Sets some colors of a palette. Those that are never set are an error if a graphic uses them.</summary>
    public TileSheet Color(int palette, int first, ReadOnlySpan<byte> colors)
    {
        var known = _palettes.TryGetValue(palette, out var all) ? all : _palettes[palette] = new Rgba[TileGraphics.ColorsPerPalette];
        for (var i = 0; i < colors.Length / 2; i++)
        {
            // The first color of a palette is never shown.
            known[first + i] = first + i == 0 ? default : TileGraphics.ReadColor(colors[(i * 2)..]);
        }

        return this;
    }

    /// <summary>Draws a list of tile map entries, row by row.</summary>
    public Image Draw(int columns, params ReadOnlySpan<int> entries)
    {
        var image = new Image(columns * TileGraphics.Size, entries.Length / columns * TileGraphics.Size);
        for (var i = 0; i < entries.Length; i++)
        {
            Draw(image, i % columns * TileGraphics.Size, i / columns * TileGraphics.Size, entries[i]);
        }

        return image;
    }

    private void Draw(Image image, int left, int top, int entry)
    {
        var (number, palette) = (entry & 0x3FF, entry >> 10 & 7);
        if (!_tiles.TryGetValue(number, out var tile) || !_palettes.TryGetValue(palette, out var colors))
        {
            throw new RomException($"A window uses tile {number} with palette {palette}, which it does not have.");
        }

        var (flipX, flipY) = ((entry & 0x4000) != 0 ? 7 : 0, (entry & 0x8000) != 0 ? 7 : 0);
        for (var pixel = 0; pixel < tile.Length; pixel++)
        {
            if (tile[pixel] == 0)
            {
                continue;
            }

            var color = colors[tile[pixel]];
            image[left + (pixel % TileGraphics.Size ^ flipX), top + (pixel / TileGraphics.Size ^ flipY)] = color.Alpha > 0
                ? color
                : throw new RomException($"Tile {number} of a window uses color {tile[pixel]} of palette {palette}, which it does not have.");
        }
    }

    /// <summary>Reads the entries of a part of a tile map.</summary>
    /// <param name="stride">How many columns the whole map has.</param>
    public static int[] Entries(ReadOnlySpan<byte> map, int stride, int left, int top, int columns, int rows)
    {
        var entries = new int[columns * rows];
        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = BinaryPrimitives.ReadUInt16LittleEndian(
                map[(((top + i / columns) * stride + left + i % columns) * BytesPerEntry)..]);
        }

        return entries;
    }
}
