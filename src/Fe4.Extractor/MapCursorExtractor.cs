using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads the cursor that surrounds a tile of the map.</summary>
public sealed class MapCursorExtractor(Rom rom)
{
    private const int Graphics = 0xDE40C0;
    private const int GraphicsPerRow = 16;
    private const int Colors = 0x8C9D00;

    // Each look has its corners in a square of 2x2. The selected one is four graphics to the right.
    private static readonly int[] Looks = [0, 4];

    /// <summary>These numbers are part of the original's code, not of its tables.</summary>
    public static MapCursorData Data { get; } = new(
        TileGraphics.Size,
        Closed: new MapCursorPosition(Near: -2, Far: 10, Ticks: 8),
        Open: new MapCursorPosition(Near: -3, Far: 11, Ticks: 24));

    public Image Extract()
    {
        const int side = 2 * TileGraphics.Size;
        var graphics = TileGraphics.ReadTiles(rom.Bytes(Graphics, 2 * GraphicsPerRow * TileGraphics.BytesPerTile));
        var colors = TileGraphics.ReadPalette(rom.Bytes(Colors, TileGraphics.BytesPerPalette));
        var image = new Image(side, Looks.Length * side);
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < side; x++)
            {
                var row = y % side / TileGraphics.Size;
                var graphic = graphics[row * GraphicsPerRow + Looks[y / side] + x / TileGraphics.Size];
                image[x, y] = colors[graphic[y % TileGraphics.Size * TileGraphics.Size + x % TileGraphics.Size]];
            }
        }

        return image;
    }
}
