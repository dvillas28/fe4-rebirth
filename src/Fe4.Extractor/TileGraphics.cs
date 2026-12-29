using System.Buffers.Binary;

namespace Fe4.Extractor;

/// <summary>Reads the console's 8x8 graphics and its palettes.</summary>
public static class TileGraphics
{
    public const int Size = 8;
    public const int BytesPerTile = 32;
    public const int ColorsPerPalette = 16;
    public const int BytesPerPalette = ColorsPerPalette * 2;

    /// <summary>Returns each tile as 64 color numbers from 0 to 15, row by row.</summary>
    public static byte[][] ReadTiles(ReadOnlySpan<byte> data)
    {
        if (data.Length % BytesPerTile != 0)
        {
            throw new RomException($"{data.Length} bytes of graphics are not a whole number of tiles.");
        }

        var tiles = new byte[data.Length / BytesPerTile][];
        for (var i = 0; i < tiles.Length; i++)
        {
            tiles[i] = ReadTile(data.Slice(i * BytesPerTile, BytesPerTile));
        }

        return tiles;
    }

    public static Rgba[] ReadPalette(ReadOnlySpan<byte> data)
    {
        var colors = new Rgba[ColorsPerPalette];
        for (var i = 0; i < colors.Length; i++)
        {
            // Graphics never show the first color of a palette: what is behind shows through.
            colors[i] = i == 0 ? default : ReadColor(data[(i * 2)..]);
        }

        return colors;
    }

    public static Rgba ReadColor(ReadOnlySpan<byte> data)
    {
        int color = BinaryPrimitives.ReadUInt16LittleEndian(data);
        return new Rgba(Widen(color), Widen(color >> 5), Widen(color >> 10), byte.MaxValue);
    }

    private static byte[] ReadTile(ReadOnlySpan<byte> data)
    {
        // Each row has its four bits per pixel spread over two pairs of bytes, 16 bytes apart.
        var pixels = new byte[Size * Size];
        for (var i = 0; i < pixels.Length; i++)
        {
            var row = i / Size * 2;
            var bit = Size - 1 - i % Size;
            pixels[i] = (byte)(
                (data[row] >> bit & 1)
                | (data[row + 1] >> bit & 1) << 1
                | (data[row + 16] >> bit & 1) << 2
                | (data[row + 17] >> bit & 1) << 3);
        }

        return pixels;
    }

    /// <summary>Turns 5 bits into 8 by repeating the top ones, so that 31 becomes 255.</summary>
    private static byte Widen(int channel)
    {
        channel &= 0x1F;
        return (byte)(channel << 3 | channel >> 2);
    }
}
